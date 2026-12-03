// ============================================================================
// BRAKEMAN: Son Sefer · RoleManager.Weather.cs
// Mekanik: Hava durumu tohumu ve sunumda elle seçilen hava.
// Neden:   Hava herkeste aynı olsun ve sunumda istenen hava gösterilebilsin diye.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

/// <summary>Hava durumu tohumu (sefer başında) ve sunumda elle seçilen hava. Bkz. WeatherSystem.</summary>
public partial class RoleManager
{
    public readonly NetworkVariable<int> WeatherSeed = new NetworkVariable<int>(0);
    /// <summary>-1: yol boyunca kendiliğinden; 0..3: sunumda seçilen hava.</summary>
    public readonly NetworkVariable<sbyte> WeatherForce = new NetworkVariable<sbyte>(-1);

    /// <summary>Sunucu: sefer başında yeni hava dizisi.</summary>
    void RollWeather()
    {
        WeatherSeed.Value = Random.Range(1, int.MaxValue);
        WeatherForce.Value = -1;
    }

    /// <summary>Sunucu (sunum modu): havayı elle seç (-1 = kendiliğinden).</summary>
    public void DevSetWeather(int w)
    {
        if (!IsServer) return;
        WeatherForce.Value = (sbyte)Mathf.Clamp(w, -1, 3);
    }
}
