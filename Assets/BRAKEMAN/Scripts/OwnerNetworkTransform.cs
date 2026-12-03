// ============================================================================
// BRAKEMAN: Son Sefer · OwnerNetworkTransform.cs
// Mekanik: Oyuncu kendi pozisyonunu kendisi gönderir.
// Neden:   FPS'de gecikmesiz hareket için.
// ============================================================================

using Unity.Netcode.Components;
using UnityEngine;

/// <summary>Oyuncu kendi pozisyonunu kendisi gönderir (FPS için gecikmesiz hareket).</summary>
[DisallowMultipleComponent]
public class OwnerNetworkTransform : NetworkTransform
{
    protected override bool OnIsServerAuthoritative()
    {
        return false;
    }
}
