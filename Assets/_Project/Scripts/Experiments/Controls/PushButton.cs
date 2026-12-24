using System;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// A momentary button. Grabbing it pushes its cap (if any) in and raises Pressed; the cap stays
/// down until released. A button with no cap is a zone of a larger part (a strip of buttons, a
/// cartridge).
/// </summary>
public class PushButton : PanelControl
{
    [Tooltip("The part that moves when pressed, or none.")]
    [SerializeField] Transform cap;
    [Tooltip("How far the cap moves when pressed, in its parent's space.")]
    [SerializeField] Vector3 pressOffset;
    [Tooltip("Seconds before it can be pressed again.")]
    [SerializeField] float cooldown = 0.15f;

    public event Action Pressed;

    Vector3 capRest;
    float readyAt;
    bool held;

    public override bool AcceptsScroll => false;

    /// <summary>Held down by the operator's hand right now.</summary>
    public bool Held => held;

    public override string Remedy => Loc.T("HIT IT");

    protected override Transform Touched => cap != null ? cap : transform;
    public override Vector3 HandPoint => cap != null ? TopOf(cap) : base.HandPoint;

    void Awake()
    {
        if (cap != null) capRest = cap.localPosition;
    }

    void OnDestroy()
    {
        if (cap != null) cap.DOKill();
    }

    public void Configure(string text, Transform movingCap, Vector3 offset)
    {
        label = text;
        cap = movingCap;
        pressOffset = offset;
    }

    public override void Grab(Camera cam, Vector2 pointer)
    {
        if (Sealed || Time.time < readyAt) return;
        readyAt = Time.time + cooldown;
        held = true;
        if (cap != null)
        {
            cap.DOKill();
            cap.DOLocalMove(capRest + pressOffset, 0.05f).SetEase(Ease.OutQuad);
        }
        Touch(ControlTouch.Down);
        Fire();
    }

    /// <summary>A press goes through, unless its contacts are bad: then it takes a few good knocks to bring them back.</summary>
    void Fire()
    {
        if (Faulty) Work(UnityEngine.Random.Range(0.22f, 0.3f));
        else Pressed?.Invoke();
    }

    public override void Twitch(float amount)
    {
        if (cap == null || held || Sealed || DOTween.IsTweening(cap)) return;
        cap.localPosition = capRest + pressOffset * (amount * 0.3f);
    }

    public override void Release()
    {
        if (!held) return;
        held = false;
        if (cap != null)
        {
            cap.DOKill();
            cap.DOLocalMove(capRest, 0.09f).SetEase(Ease.OutBack);
        }
        Touch(ControlTouch.Up);
    }

    public override void Interact(int direction)
    {
        if (Sealed || direction < 0 || Time.time < readyAt) return;
        readyAt = Time.time + cooldown;
        if (cap != null)
        {
            cap.DOKill();
            cap.localPosition = capRest;
            cap.DOLocalMove(capRest + pressOffset, 0.06f).SetLoops(2, LoopType.Yoyo);
        }
        Touch(ControlTouch.Down);
        Fire();
    }
}
