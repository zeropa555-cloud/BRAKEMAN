// ============================================================================
// BRAKEMAN: Son Sefer · PassSlot.cs
// Mekanik: Servis tezgahındaki tabak yeri: [E] tabağı al / bırak.
// Neden:   Aşçı ile servis yapan arasındaki aktarım noktası.
// ============================================================================

using UnityEngine;

/// <summary>Servis tezgahındaki tabak yeri: [E] tabağı al / elindekini bırak. Kitchen kurar.</summary>
public class PassSlot : Interactable
{
    public int index;

    public static PassSlot[] Create(Transform pass, int count)
    {
        var arr = new PassSlot[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("PassSlot_" + i);
            go.transform.SetParent(pass, false);
            int col = i / 3, row = i % 3;
            go.transform.localPosition = new Vector3(-0.13f + col * 0.26f, 1.01f, -0.42f + row * 0.42f);
            var c = go.AddComponent<BoxCollider>();
            c.isTrigger = true;
            c.size = new Vector3(0.24f, 0.18f, 0.36f);
            c.center = new Vector3(0f, 0.06f, 0f);
            var s = go.AddComponent<PassSlot>();
            s.index = i;
            arr[i] = s;
        }
        return arr;
    }

    public override string GetPrompt(PlayerController player)
    {
        var k = Kitchen.Instance;
        if (k == null || index >= k.Pass.Count) return null;
        byte b = k.Pass[index];
        byte carry = player.CarryDish.Value;
        if (b != 0)
        {
            string n = $"{Kitchen.DishName(Kitchen.DishOf(b))} ({Kitchen.QualityName(Kitchen.QualityOf(b))})";
            if (carry != 0) return n + " — elin dolu";
            if (player.CarryingCoal.Value || SecretMission.LocalHandsBusy) return n + " — elin dolu";
            return n + "    [E] al, yolcuya götür";
        }
        if (carry != 0) return "Boş yer    [E] tabağı bırak";
        return null;
    }

    public override void Interact(PlayerController player)
    {
        var k = Kitchen.Instance;
        if (k == null || index >= k.Pass.Count) return;
        if (k.Pass[index] != 0)
        {
            if (player.CarryDish.Value == 0 && !player.CarryingCoal.Value && !SecretMission.LocalHandsBusy) k.TakeRpc(index);
        }
        else if (player.CarryDish.Value != 0) k.PutRpc(index);
    }
}
