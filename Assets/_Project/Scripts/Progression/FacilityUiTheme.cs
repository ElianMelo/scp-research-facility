using TMPro;
using UnityEngine;

/// <summary>
/// The assets the facility's code-built screens need at runtime, loaded from Resources: the VT323
/// terminal font. Written by Tools → Experiments → Build Main Menu (MainMenuBuilder).
/// </summary>
[CreateAssetMenu(menuName = "SCP/Facility UI Theme")]
public class FacilityUiTheme : ScriptableObject
{
    public TMP_FontAsset font;
}
