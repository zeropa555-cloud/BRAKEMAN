// ============================================================================
// BRAKEMAN: Son Sefer · SiteVariant.cs
// Mekanik: Bir yağma durağının olası yerleşimlerinden biri.
// Neden:   Rastgele seçimi sahnede yer tutucu olarak tanımlamak için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Bir yağma durağının olası yerleşimlerinden biri (0 = durağın asıl yerleşimi, 1 = Yanan Köy,
/// 2 = Askerî Tren Enkazı, 3 = Sahra Hastanesi). Her seferin başında kurucu her yağma durağı için birini seçer
/// (LootSites); seçilen açılır, diğerleri kapanır, durağın adı değişir.
/// Sahne kurucu bunları istasyonun altına koyar; içindeki yerleşim prefabını elle düzenleyebilirsin.
/// </summary>
public class SiteVariant : MonoBehaviour
{
    public int id;
    [Tooltip("Bu yerleşim seçilince durağın adı (boşsa asıl ad kalır).")]
    public string siteName;
    [TextArea] public string arrivalNote;
}
