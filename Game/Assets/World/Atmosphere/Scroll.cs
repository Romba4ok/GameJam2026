using UnityEngine;

// Медленно двигает текстуру: струи дождя на стекле.
public class Scroll : MonoBehaviour
{
    public Vector2 speed = new Vector2(0, 0.35f);
    Renderer view;
    MaterialPropertyBlock block;
    Vector2 offset;

    void Start()
    {
        view = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        offset = new Vector2(Mathf.Repeat(transform.position.x * 0.37f, 1f), Mathf.Repeat(transform.position.z * 0.61f, 1f));
    }

    void Update()
    {
        offset += speed * (Time.deltaTime * WorldClock.Rate);
        var scale = view.sharedMaterial.GetTextureScale("_BaseMap");
        block.SetVector("_BaseMap_ST", new Vector4(scale.x, scale.y, Mathf.Repeat(offset.x, 1f), Mathf.Repeat(offset.y, 1f)));
        view.SetPropertyBlock(block);
    }
}
