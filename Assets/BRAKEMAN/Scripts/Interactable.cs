using UnityEngine;

/// <summary>E tuşuyla etkileşime girilebilen her şeyin temeli.</summary>
public abstract class Interactable : MonoBehaviour
{
    public abstract string GetPrompt(PlayerController player);
    public abstract void Interact(PlayerController player);

    /// <summary>Q tuşu (isteğe bağlı).</summary>
    public virtual void InteractSecondary(PlayerController player)
    {
    }

    /// <summary>E basılı tutulduğu sürece her kare çağrılır (isteğe bağlı).</summary>
    public virtual void InteractHold(PlayerController player)
    {
    }
}
