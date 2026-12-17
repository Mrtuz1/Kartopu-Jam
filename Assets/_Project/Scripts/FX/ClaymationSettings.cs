using System;
using UnityEngine;

// Kil animasyonunun bütün ayarları tek yerde: Assets/_Project/Resources/Claymation.asset
// Oyun çalışırken de değiştirilebilir; dosyada saklandığı için Play'i durdurunca kaybolmaz.
[CreateAssetMenu(menuName = "Kartopu/Claymation ayarları")]
public class ClaymationSettings : ScriptableObject
{
    [Header("Stepped animasyon: bütün sahne aynı saatte")]
    [Tooltip("Saniyede kaç poz. Küçülttükçe daha takılmalı kil animasyonu; 60 = akıcı.")]
    [Range(3f, 60f)] public float posesPerSecond = 12f;

    [Header("Kil kaynaması: yoğrulma izi her pozda hafifçe kayar")]
    [Tooltip("0 = kapalı. Dokunun bir tekrarının bu kadarlık payı kadar kayar.")]
    [Range(0f, 0.15f)] public float boil = 0.025f;

    [Serializable]
    public class Icon
    {
        [Tooltip("En uzun kenarı (m)")] public float size = 1.7f;
        [Tooltip("Kutunun merkezine göre yükseklik (m); yer -0.8")] public float height = 0.1f;
        [Tooltip("Kameraya doğru yatırma (derece)")] public float tilt = 35f;
        [Tooltip("Dik ekseninde sürekli dönüş, derece/sn (madeni para gibi)")] public float spin;
        [Tooltip("Yüz düzleminde sürekli dönüş, derece/sn (tekerlek gibi)")] public float roll;
        [Tooltip("power.blend'deki animasyonun hızı (1 = dosyadaki)")] public float animationSpeed = 1f;
    }

    [Header("Güç kutuları")]
    public Icon turbo = new Icon();
    public Icon dondurma = new Icon { roll = 90f };
    public Icon portal = new Icon { size = 2f, tilt = 10f };
    public Icon camur = new Icon { size = 2.2f, height = -0.8f, tilt = 0f };
    public Icon ofke = new Icon { size = 1.9f };

    public Icon For(PickupKind kind)
    {
        switch (kind)
        {
            case PickupKind.Turbo: return turbo;
            case PickupKind.Freeze: return dondurma;
            case PickupKind.Teleport: return portal;
            case PickupKind.Mud: return camur;
            default: return ofke;
        }
    }
}
