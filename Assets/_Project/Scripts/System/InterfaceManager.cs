using UnityEngine;

/// <summary>What stands on the room's screen all the time: the run's card (KnowledgeCard), which reads its own figures.</summary>
public class InterfaceManager : MonoBehaviour
{
    void Awake() => gameObject.AddComponent<KnowledgeCard>();
}
