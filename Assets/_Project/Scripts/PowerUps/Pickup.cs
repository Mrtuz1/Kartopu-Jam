using UnityEngine;

public enum PickupKind { Turbo, Freeze, Teleport, Mud, Rage }

// Haritada beliren power-up ya da anti.
//  - Power-up (Turbo, Freeze, Teleport): yalnızca oyuncu alır, kartopları içinden geçer.
//  - Anti (Mud, Rage): kartopu da tetikler ve o zaman oyuncunun aleyhine çalışır.
// Değerler her prefab'da ayrı ayrı Inspector'dan ayarlanır.
public class Pickup : MonoBehaviour
{
    public PickupKind kind;
    [Tooltip("Etkinin süresi (sn).")]
    public float duration = 4f;
    [Tooltip("Oyuncu alınca max hız çarpanı (Turbo, Mud, Teleport).")]
    public float playerSpeed = 1f;
    [Tooltip("Etkilenen kartoplarının hız çarpanı (Mud: çarpan top, Rage: hepsi).")]
    public float ballSpeed = 1f;

    [HideInInspector] public PickupSpawner spawner;
    private float expiresAt;

    private bool IsAnti => kind == PickupKind.Mud || kind == PickupKind.Rage;

    public string Label
    {
        get
        {
            switch (kind)
            {
                case PickupKind.Turbo: return "TURBO";
                case PickupKind.Freeze: return "DONDUR";
                case PickupKind.Teleport: return "IŞINLAN";
                case PickupKind.Mud: return "ÇAMUR";
                default: return "ÖFKE";
            }
        }
    }

    public void Show(Vector3 position, float lifetime)
    {
        transform.position = position;
        expiresAt = Time.time + lifetime;
        gameObject.SetActive(true);
    }

    void Update()
    {
        if (Time.time >= expiresAt) gameObject.SetActive(false);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!gameObject.activeSelf) return; // aynı adımda ikinci kez tetiklenmesin

        Controls player = other.GetComponent<Controls>();
        if (player != null)
        {
            ApplyToPlayer(player);
            gameObject.SetActive(false);
            return;
        }

        Momentum ball = other.GetComponent<Momentum>();
        if (ball != null && IsAnti)
        {
            ApplyToBall(ball);
            gameObject.SetActive(false);
        }
    }

    void ApplyToPlayer(Controls player)
    {
        switch (kind)
        {
            case PickupKind.Turbo:
                player.ApplySpeedEffect(playerSpeed, duration);
                spawner.Announce("TURBO!");
                break;
            case PickupKind.Freeze:
                foreach (Momentum ball in Momentum.Active) ball.Stun(duration);
                spawner.Announce("KARTOPLARI DONDU!");
                break;
            case PickupKind.Teleport:
                spawner.TeleportToFarCorner(player);
                player.ApplySpeedEffect(playerSpeed, duration);
                spawner.Announce("IŞINLANDIN!");
                break;
            case PickupKind.Mud:
                player.ApplySpeedEffect(playerSpeed, duration);
                spawner.Announce("ÇAMURA BASTIN!");
                break;
            case PickupKind.Rage:
                Enrage();
                break;
        }
    }

    void ApplyToBall(Momentum ball)
    {
        if (kind == PickupKind.Rage)
        {
            Enrage();
            return;
        }

        ball.Charge(ballSpeed, duration); // çamur: çarpan top oyuncuya doğru fırlar
        spawner.Announce("BİR TOP SANA FIRLADI!");
    }

    void Enrage()
    {
        foreach (Momentum ball in Momentum.Active) ball.Boost(ballSpeed, duration);
        spawner.Announce("KARTOPLARI ÖFKELENDİ!");
    }
}
