using UnityEngine;

/// <summary>A print with words in it (a stamp): it is the one in the player's language (Loc.Picture), given the English one.</summary>
[RequireComponent(typeof(Renderer))]
public class LocalizedPicture : MonoBehaviour
{
    [SerializeField] string key;
    [SerializeField] Texture2D english;

    static MaterialPropertyBlock block;

    public void Configure(string name, Texture2D usual)
    {
        key = name;
        english = usual;
    }

    void OnEnable() { Loc.Changed += Show; Show(); }
    void OnDisable() => Loc.Changed -= Show;

    void Show()
    {
        if (english == null) return;
        block ??= new MaterialPropertyBlock();
        var r = GetComponent<Renderer>();
        r.GetPropertyBlock(block);
        block.SetTexture("_BaseMap", Loc.Picture(key, english));
        r.SetPropertyBlock(block);
    }
}
