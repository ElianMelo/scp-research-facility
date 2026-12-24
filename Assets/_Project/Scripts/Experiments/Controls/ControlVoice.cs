using UnityEngine;

/// <summary>What a control sounds like in the hand.</summary>
public enum ControlVoice { Button, Key, Knob, Slider, Lever, Toggle, Lock, Wheel, Cartridge, Breaker, Handle, Tap, Stop }

/// <summary>What the hand just did with it.</summary>
public enum ControlTouch
{
    /// <summary>Took hold of it, or pushed it in.</summary>
    Down,
    /// <summary>Moved it through a detent.</summary>
    Step,
    /// <summary>Brought it up against its end stop.</summary>
    Stop,
    /// <summary>Let go.</summary>
    Up,
    /// <summary>A control has just been fitted to the desk.</summary>
    Fitted,
}

/// <summary>The recording for each touch of each kind of control.</summary>
public static class ControlSounds
{
    /// <summary>The clip and how loud it is; no clip where that touch makes no sound.</summary>
    public static (AudioClip clip, float volume) For(ControlVoice voice, ControlTouch touch)
    {
        if (touch == ControlTouch.Fitted) return (SoundBank.Any("Latch"), 0.55f);
        var (key, volume) = voice switch
        {
            ControlVoice.Button => touch switch { ControlTouch.Down => ("Press", 0.8f), ControlTouch.Up => ("Release", 0.5f), _ => (null, 0f) },
            ControlVoice.Key => touch switch { ControlTouch.Down => ("Tap", 0.7f), ControlTouch.Up => ("Release", 0.25f), _ => (null, 0f) },
            ControlVoice.Knob => touch switch { ControlTouch.Step => ("Knob", 0.6f), ControlTouch.Stop => ("Knob", 0.85f), _ => (null, 0f) },
            ControlVoice.Slider => touch switch { ControlTouch.Step => ("Slide", 0.55f), ControlTouch.Stop => ("Toggle", 0.4f), _ => (null, 0f) },
            ControlVoice.Lever => touch switch { ControlTouch.Down => ("Relay", 0.25f), ControlTouch.Step => ("Lever", 0.8f), ControlTouch.Stop => ("LeverStop", 1f), _ => (null, 0f) },
            ControlVoice.Toggle => touch switch { ControlTouch.Step => ("Toggle", 0.8f), ControlTouch.Stop => ("Toggle", 0.8f), _ => (null, 0f) },
            ControlVoice.Lock => touch switch { ControlTouch.Down => ("Relay", 0.2f), ControlTouch.Step => ("Key", 0.75f), ControlTouch.Stop => ("Key", 0.85f), _ => (null, 0f) },
            ControlVoice.Wheel => touch switch { ControlTouch.Step => ("Wheel", 0.7f), ControlTouch.Stop => ("LeverStop", 0.6f), _ => (null, 0f) },
            ControlVoice.Cartridge => touch switch { ControlTouch.Down => ("Cartridge", 0.75f), _ => (null, 0f) },
            ControlVoice.Handle => touch switch { ControlTouch.Down => ("Relay", 0.45f), ControlTouch.Step => ("Wheel", 0.5f), ControlTouch.Stop => ("LeverStop", 0.8f), _ => (null, 0f) },
            ControlVoice.Stop => touch switch { ControlTouch.Down => ("Press", 0.9f), ControlTouch.Stop => ("Breaker", 0.9f), ControlTouch.Up => ("Release", 0.6f), _ => (null, 0f) },
            ControlVoice.Tap => touch switch { ControlTouch.Down => ("Toggle", 0.6f), ControlTouch.Up => ("Release", 0.45f), _ => (null, 0f) },
            _ => touch switch { ControlTouch.Down => ("Latch", 0.35f), ControlTouch.Step => ("Lever", 0.7f), ControlTouch.Stop => ("Breaker", 1f), _ => ((string)null, 0f) },
        };
        return key == null ? (null, 0f) : (SoundBank.Any(key), volume);
    }
}
