using UnityEngine;
/// <summary>Yere düşen fişek: dünya sabit olduğu için yerinde kalır (tren uzaklaşır), sadece titrer.</summary>
public class GroundDrift : MonoBehaviour
{
    Light lightComp;

    void Awake() => lightComp = GetComponent<Light>();

    void Update()
    {
        if (lightComp != null) lightComp.intensity = 5f + Mathf.PerlinNoise(Time.time * 8f, 0f) * 2.5f;
    }
}
