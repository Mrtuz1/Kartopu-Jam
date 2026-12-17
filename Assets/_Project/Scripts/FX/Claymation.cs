using UnityEngine;

// Sahnenin tek stepped saati. Hareket eden her görüntü (kartopu, kedi, boss, güç kutuları, engeller,
// çığ, parçacıklar) aynı karede yeni poza geçer. Fizik, girdi, kamera ve arayüz akıcı kalır.
// Sahneye elle eklenmez, oyun başlarken kendisi kurulur.
[DefaultExecutionOrder(-950)] // herkesten önce: aynı karede herkes aynı cevabı alsın
public class Claymation : MonoBehaviour
{
    public static ClaymationSettings Settings { get; private set; }
    public static bool Tick { get; private set; }   // bu karede yeni poz başlıyor
    public static float Now { get; private set; }   // son pozun zamanı (Time.time'ın adımlı hali)
    public static float StepLength => 1f / Settings.posesPerSecond;

    private static readonly int BoilId = Shader.PropertyToID("_ClayBoil");
    private int frame = -1;
    private int realFrame = -1;

    // Menü gibi oyun dururken de oynayan görüntüler için aynı hızda ikinci bir saat
    public static bool UnscaledTick { get; private set; }
    public static float UnscaledNow { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        Settings = Resources.Load<ClaymationSettings>("Claymation");
        if (Settings == null) Settings = ScriptableObject.CreateInstance<ClaymationSettings>();
        var go = new GameObject("Claymation");
        DontDestroyOnLoad(go);
        go.AddComponent<Claymation>();
    }

    private static readonly int BoilOnId = Shader.PropertyToID("_Boil");
    private static MaterialPropertyBlock block;

    // Doku titremesi yalnız hareket eden görüntülerde: duran nesnede göz yoruyor
    public static void Boil(Renderer[] renderers, bool moving)
    {
        if (block == null) block = new MaterialPropertyBlock();
        block.SetFloat(BoilOnId, moving ? 1f : 0f);
        foreach (Renderer r in renderers) r.SetPropertyBlock(block);
    }

    void Update()
    {
        int real = Mathf.FloorToInt(Time.unscaledTime * Settings.posesPerSecond);
        UnscaledTick = real != realFrame;
        realFrame = real;
        UnscaledNow = real / Settings.posesPerSecond;

        int now = Mathf.FloorToInt(Time.time * Settings.posesPerSecond);
        Tick = now != frame; // oyun durunca Time.time durur: poz da durur
        if (!Tick) return;

        frame = now;
        Now = now / Settings.posesPerSecond;
        Shader.SetGlobalVector(BoilId, Random.insideUnitSphere * Settings.boil);
    }

    void OnDestroy() { Shader.SetGlobalVector(BoilId, Vector4.zero); }
}
