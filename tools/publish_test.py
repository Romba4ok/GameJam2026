"""Новая сборка тестировщику одной командой: тесты, сборка, zip в GitHub Releases, комментарий в инструкцию.

    python -E tools/publish_test.py "Что добавлено" заметки.md
    python -E tools/publish_test.py "Что добавлено" заметки.md --dry-run   (без тестов и без публикации)
"""
import os
import subprocess
import sys
import zipfile

TESTER = "@Elina095"
BUILD, ZIP = "build/Windows", "build/TheThirteenthHour-test.zip"


def run(*command, **options):
    return subprocess.run(command, check=True, capture_output=True, encoding="utf-8", **options).stdout.strip()


def next_number(tags):
    return 1 + max((int(t[5:]) for t in tags if t.startswith("test-") and t[5:].isdigit()), default=0)


def pack():
    # Репозиторий и сборки публичные: пути из профиля этого компьютера не должны попасть в архив.
    profile = os.environ["USERPROFILE"]
    needles = [p.encode(e) for p in (profile, profile.replace("\\", "/")) for e in ("utf-8", "utf-16-le")]
    with zipfile.ZipFile(ZIP, "w", zipfile.ZIP_DEFLATED) as archive:
        for root, folders, files in os.walk(BUILD):
            folders[:] = [f for f in folders if "DoNotShip" not in f]
            for name in files:
                path = os.path.join(root, name)
                with open(path, "rb") as file:
                    data = file.read()
                if any(n in data for n in needles):
                    sys.exit("СТОП: путь с этого компьютера внутри " + path)
                archive.writestr(os.path.relpath(path, BUILD).replace(os.sep, "/"), data)
    with zipfile.ZipFile(ZIP) as archive:
        if archive.testzip() or "TheThirteenthHour.exe" not in archive.namelist():
            sys.exit("СТОП: архив повреждён или в нём нет игры")


def main():
    assert next_number(["test-9", "test-10", "v1", "test-x"]) == 11 and next_number([]) == 1
    arguments = [a for a in sys.argv[1:] if a != "--dry-run"]
    dry = "--dry-run" in sys.argv
    if len(arguments) != 2:
        sys.exit(__doc__)
    title, notes_path = arguments
    with open(notes_path, encoding="utf-8-sig") as file:
        notes = file.read().strip()
    if not notes:
        sys.exit("СТОП: заметки пустые, напиши, что нового и что проверить")
    os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))

    # Сборка должна соответствовать тому, что лежит в develop на GitHub.
    run("git", "fetch", "-q", "origin", "develop")
    head = run("git", "rev-parse", "HEAD")
    if run("git", "branch", "--show-current") != "develop" or head != run("git", "rev-parse", "origin/develop"):
        sys.exit("СТОП: нужна ветка develop, совпадающая с origin/develop (сначала commit и push)")
    if run("git", "status", "--porcelain", "--", "Game", "tools"):
        sys.exit("СТОП: в Game/ или tools/ есть незакоммиченные изменения")

    if not dry:
        tests = subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "tools/run_tests.ps1", "-Build", "-Final"])
        if tests.returncode:
            sys.exit("СТОП: тесты не прошли, сборка не опубликована")
    pack()

    number = next_number(run("gh", "release", "list", "--limit", "200", "--json", "tagName", "--jq", ".[].tagName").split())
    tag, name = f"test-{number}", f"Тестовая сборка {number}: {title}"
    download = "Скачай `TheThirteenthHour-test.zip`, распакуй всю папку и запусти `TheThirteenthHour.exe`."
    if dry:
        print(f"ПРОВЕРКА: было бы опубликовано {tag} «{name}», архив {os.path.getsize(ZIP) // 2**20} МБ")
        return
    url = run("gh", "release", "create", tag, ZIP, "--target", head, "--prerelease", "--title", name,
              "--notes-file", "-", input=f"{notes}\n\n{download}\n")
    print("Сборка:", url)
    issue = run("gh", "issue", "list", "--label", "playtest", "--json", "number", "--jq", ".[0].number")
    print("Инструкция:", run("gh", "issue", "comment", issue, "--body-file", "-",
                             input=f"{TESTER}, новая сборка: {url}\n{download}\n\n{notes}\n"))


if __name__ == "__main__":
    main()
