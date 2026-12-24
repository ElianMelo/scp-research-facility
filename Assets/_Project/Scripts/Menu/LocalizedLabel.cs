using TMPro;
using UnityEngine;

/// <summary>Printed words that nothing else writes: they are in the player's language (Loc), given in English.</summary>
public class LocalizedLabel : MonoBehaviour
{
    [SerializeField] string english;

    public void Configure(string words)
    {
        english = words;
        GetComponent<TMP_Text>().text = words;
    }

    void OnEnable() { Loc.Changed += Write; Write(); }
    void OnDisable() => Loc.Changed -= Write;
    void Write() => GetComponent<TMP_Text>().text = Loc.T(english);
}
