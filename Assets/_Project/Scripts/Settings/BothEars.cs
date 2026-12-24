using UnityEngine;

/// <summary>On the listener: gives both ears the whole of what is heard (GameSettings.Mono).</summary>
public class BothEars : MonoBehaviour
{
    void OnAudioFilterRead(float[] data, int channels)
    {
        if (channels < 2) return;
        for (int i = 0; i + channels <= data.Length; i += channels)
        {
            float all = 0f;
            for (int c = 0; c < channels; c++) all += data[i + c];
            all /= channels == 2 ? 2f : Mathf.Sqrt(channels) * 1.2f;
            for (int c = 0; c < channels; c++) data[i + c] = all;
        }
    }
}
