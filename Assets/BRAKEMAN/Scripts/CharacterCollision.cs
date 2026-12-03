// ============================================================================
// BRAKEMAN: Son Sefer · CharacterCollision.cs
// Mekanik: Karakterlerin birbiriyle çarpışmasını kapatır.
// Neden:   Dar vagon koridorunda oyuncular ve botlar birbirine takılıyordu.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncular ve botlar dar vagon koridorunda birbirine takılmasın:
/// karakterlerin CharacterController'ları birbiriyle çarpışmaz (botlar yan yana kayarak geçer).
/// </summary>
public static class CharacterCollision
{
    static readonly List<CharacterController> all = new List<CharacterController>();

    public static IReadOnlyList<CharacterController> All => all;

    public static void Register(CharacterController cc)
    {
        if (cc == null) return;
        all.RemoveAll(c => c == null);
        foreach (var o in all)
            if (o != cc) Physics.IgnoreCollision(cc, o, true);
        if (!all.Contains(cc)) all.Add(cc);
    }

    public static void Unregister(CharacterController cc) => all.Remove(cc);
}
