using UnityEngine;

// Efektler kodla üretilir; müzik, çığ ve uyarısı, düşme, kar çıtırtısı, vuruş yumruğu, çamur, turbo, dondurma rüzgârı, öfke, kazanma ve ışınlanma anonsu verilen dosyalardır (yoksa kodla üretilenler).
// Müziğin temposu (pitch: hem hız hem tizlik) kovalamacada seviyeyle yükselir, final başlayınca
// birkaç saniyede normale döner, sonra boss'a inen her vuruşta yine yükselir.
// Genel ses düzeyi ayarlar menüsünden gelir (AudioListener.volume).
public class Sfx : MonoBehaviour
{
    public enum Id { Merge, Thud, Crunch, Hit, Dash, Rumble, Charge, Smash, TierUp, Win, SnowHit }

    [SerializeField, Range(0f, 1f)] private float effectVolume = 0.8f;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.3f;
    [SerializeField] private AudioClip musicClip;

    [Header("Dosyadan sesler")]
    [SerializeField] private AudioClip crunchClip;            // kartopu birleşmesi ve duvara çarpması
    [SerializeField] private AudioClip punchClip;             // oyuncu vurulup savrulunca
    [SerializeField] private AudioClip warningClip;           // çığ uyarısı: çığ sesinden önce gelen güm
    [SerializeField] private float warningSkip = 0.3f;        // dosyanın başındaki sessizlik atlanır
    [SerializeField] private float avalancheDelay = 0.8f;     // uyarıdan bu kadar sn sonra çığ sesi
    [SerializeField] private AudioClip avalancheClip;
    [SerializeField] private AudioClip fallClip;              // ıslık + çarpma
    [SerializeField] private float fallImpactAt = 5.06f;      // dosyada çarpmanın başladığı saniye
    [SerializeField] private AudioClip teleportClip;          // ışınlanma: metro anonsu
    [SerializeField] private AudioClip mudClip;               // oyuncu çamura basınca
    [SerializeField] private AudioClip turboClip;             // turbo alınca
    [SerializeField] private AudioClip windClip;              // dondurma süresince rüzgâr
    [SerializeField] private float windSkip = 0.4f;           // dosyanın başındaki sessizlik atlanır
    [SerializeField] private AudioClip rageClip;              // öfke kutusu tetiklenince
    [SerializeField] private AudioClip gloryClip;             // oyun kazanılınca

    [Header("Tempo")]
    [SerializeField] private float pitchPerStep = 0.06f;     // kovalamacada her seviyede
    [SerializeField] private float pitchPerBossHit = 0.045f; // finalde her vuruşta
    [SerializeField] private float calmSeconds = 4f;         // final başlarken normale dönüş

    public static int BossHits; // boss'a inen toplam vuruş (BossFight artırır)

    private bool inFinal;
    private float calmRate, calmUntil;

    private const int Rate = 22050;
    private static Sfx instance;

    private AudioClip[] clips;
    private readonly AudioSource[] voices = new AudioSource[10];
    private float[] lastPlayed;
    private AudioSource music;
    private AudioSource warning, avalanche, fall, teleport, mud, turbo, wind, rage; // uzun sesler: kendi kaynakları
    private readonly System.Collections.Generic.List<AudioSource> longSources = new System.Collections.Generic.List<AudioSource>(); // oyun durunca beklerler
    private Coroutine windFade;
    private bool held;
    private int next;

    void Awake()
    {
        instance = this;
        BossHits = 0;
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = gameObject.AddComponent<AudioSource>();
            voices[i].playOnAwake = false;
        }

        var random = new System.Random(7);
        System.Func<float> noise = () => (float)random.NextDouble() * 2f - 1f;

        clips = new AudioClip[System.Enum.GetValues(typeof(Id)).Length];
        lastPlayed = new float[clips.Length];

        // Birleşme: yumuşak "pof-pop"
        clips[(int)Id.Merge] = Make(0.22f, (t, u) => (Sine(t, Mathf.Lerp(520f, 180f, u)) * 0.8f + noise() * 0.25f * (1f - u)) * Fade(u, 2f));
        // Çarpma: boğuk küt
        float low = 0f;
        clips[(int)Id.Thud] = Make(0.16f, (t, u) => { low += (noise() - low) * 0.12f; return (Sine(t, 85f) * 0.7f + low) * Fade(u, 3f); });
        // Engel kırılması: çıtır kar
        float grain = 0f;
        clips[(int)Id.Crunch] = Make(0.4f, (t, u) => { if (random.NextDouble() < 0.06) grain = noise(); return (grain * 0.7f + noise() * 0.2f) * Fade(u, 1.5f); });
        // Oyuncu vuruldu: inen ton
        clips[(int)Id.Hit] = Make(0.35f, (t, u) => (Mathf.PingPong(t * Mathf.Lerp(380f, 110f, u) * 2f, 1f) * 2f - 1f) * 0.7f * Fade(u, 1f));
        // Dash: kısa vuu
        float air = 0f;
        clips[(int)Id.Dash] = Make(0.25f, (t, u) => { air += (noise() - air) * Mathf.Lerp(0.1f, 0.6f, u); return air * Mathf.Sin(u * Mathf.PI) * 0.8f; });
        // Çığ: uzun uğultu
        float deep = 0f, mid = 0f;
        clips[(int)Id.Rumble] = Make(4.5f, (t, u) =>
        {
            deep += (noise() - deep) * 0.02f;
            mid += (noise() - mid) * 0.1f;
            return Mathf.Clamp((deep * 4f + mid * 0.5f) * Mathf.Sin(u * Mathf.PI) * (0.8f + 0.2f * Sine(t, 9f)), -1f, 1f);
        });
        // Boss hücumu: yükselen homurtu
        clips[(int)Id.Charge] = Make(0.6f, (t, u) => (Sine(t, Mathf.Lerp(60f, 190f, u * u)) * 0.6f + Sine(t, Mathf.Lerp(90f, 285f, u * u)) * 0.3f) * Mathf.Sin(u * Mathf.PI * 0.9f));
        // Bina yıkılması: büyük patırtı
        float rubble = 0f;
        clips[(int)Id.Smash] = Make(1.1f, (t, u) => { rubble += (noise() - rubble) * 0.2f; return Mathf.Clamp(Sine(t, Mathf.Lerp(70f, 35f, u)) * 0.7f + rubble * 1.3f, -1f, 1f) * Fade(u, 2f); });
        // Yeni seviye: çıkan üç nota
        clips[(int)Id.TierUp] = Make(0.5f, (t, u) => Bell(t, u * 3f, new[] { 523f, 659f, 784f }) * 0.6f);
        // Kazanma
        clips[(int)Id.Win] = Make(1.8f, (t, u) => Bell(t, u * 8f, new[] { 523f, 659f, 784f, 1047f, 784f, 1047f, 1319f, 1568f }) * 0.6f);

        warning = LongSource();
        avalanche = LongSource();
        fall = LongSource();
        teleport = LongSource();
        mud = LongSource();
        turbo = LongSource();
        wind = LongSource();
        rage = LongSource();

        // Kartopu sesleri: dosya varsa o, yoksa üretilenler
        clips[(int)Id.SnowHit] = crunchClip != null ? crunchClip : clips[(int)Id.Thud];
        if (crunchClip != null) clips[(int)Id.Merge] = crunchClip;
        if (punchClip != null) clips[(int)Id.Hit] = punchClip;
        if (gloryClip != null) clips[(int)Id.Win] = gloryClip;

        music = gameObject.AddComponent<AudioSource>();
        music.clip = musicClip != null ? musicClip : Music();
        music.loop = true;
        music.volume = musicVolume;
        music.Play();
    }

    AudioSource LongSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        longSources.Add(source);
        return source;
    }

    void Update()
    {
        bool paused = Time.timeScale == 0f;
        if (paused != held)
        {
            held = paused;
            foreach (AudioSource source in longSources)
                if (paused) source.Pause();
                else source.UnPause();
        }

        GameProgress progress = GameProgress.Instance;
        if (progress == null) return;
        bool final = progress.State != GameProgress.Phase.Chase;
        if (final && !inFinal)
        {
            calmRate = Mathf.Abs(music.pitch - 1f) / calmSeconds;
            calmUntil = Time.unscaledTime + calmSeconds;
        }
        inFinal = final;

        float pitch = final ? 1f + BossHits * pitchPerBossHit : 1f + (progress.Step - 1) * pitchPerStep;
        float rate = final && Time.unscaledTime < calmUntil ? calmRate : 0.12f;
        float volume = progress.State == GameProgress.Phase.Won ? 0f : musicVolume;
        music.pitch = Mathf.MoveTowards(music.pitch, pitch, Time.unscaledDeltaTime * rate);
        music.volume = Mathf.MoveTowards(music.volume, volume, Time.unscaledDeltaTime * 0.5f);
    }

    // Kovalamacada çığ: önce güm (uyarı), ardından çığın kendi sesi
    public static void AvalancheWarning()
    {
        if (instance == null) return;
        if (instance.warningClip == null) { Avalanche(); return; }
        AudioSource source = instance.warning;
        source.clip = instance.warningClip;
        source.volume = instance.effectVolume;
        source.time = Mathf.Min(instance.warningSkip, instance.warningClip.length - 0.1f);
        source.Play();
        instance.StartCoroutine(instance.AvalancheAfter(instance.avalancheDelay));
    }

    System.Collections.IEnumerator AvalancheAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds); // oyun durursa bekleme de durur
        Avalanche();
    }

    public static void Avalanche()
    {
        if (instance == null) return;
        if (instance.avalancheClip == null) { Play(Id.Rumble); return; }
        instance.avalanche.clip = instance.avalancheClip;
        instance.avalanche.volume = instance.effectVolume;
        instance.avalanche.Play();
    }

    // Düşüş: dosyanın çarpma anı tam yere inişe denk gelecek yerden başlar.
    // seconds: inişe kalan süre; speed > 1 sesi hızlandırır ve tizleştirir
    public static void Fall(float seconds, float speed)
    {
        if (instance == null || instance.fallClip == null) return;
        AudioSource source = instance.fall;
        float lead = instance.fallImpactAt - seconds * speed; // dosyanın başından atlanacak kısım
        source.Stop();
        source.clip = instance.fallClip;
        source.volume = instance.effectVolume;
        source.pitch = speed;
        source.time = Mathf.Clamp(lead, 0f, instance.fallClip.length - 0.1f);
        if (lead < 0f) source.PlayDelayed(-lead / speed);
        else source.Play();
    }

    // İniş: çarpma sesi düşme dosyasında var; dosya yoksa eski patırtı
    public static void Landed()
    {
        if (instance != null && instance.fallClip == null) Play(Id.Smash);
    }

    // Işınlanma anonsu: müziğin üstünden duyulsun diye tam seste
    public static void Teleport()
    {
        if (instance == null || instance.teleportClip == null) return;
        instance.teleport.clip = instance.teleportClip;
        instance.teleport.Play();
    }

    public static void Turbo()
    {
        if (instance == null || instance.turboClip == null) return;
        instance.turbo.clip = instance.turboClip;
        instance.turbo.volume = instance.effectVolume;
        instance.turbo.Play();
    }

    public static void Rage()
    {
        if (instance == null || instance.rageClip == null) return;
        instance.rage.clip = instance.rageClip;
        instance.rage.volume = instance.effectVolume;
        instance.rage.Play();
    }

    public static void Mud()
    {
        if (instance == null || instance.mudClip == null) return;
        instance.turbo.Stop(); // çamur turboyu keser
        instance.mud.clip = instance.mudClip;
        instance.mud.Play();
    }

    // Dondurma: rüzgâr büyüyle birlikte biter, son yarım saniyede kısılır
    public static void Freeze(float seconds)
    {
        if (instance == null || instance.windClip == null) return;
        if (instance.windFade != null) instance.StopCoroutine(instance.windFade); // üst üste alınırsa baştan
        AudioSource source = instance.wind;
        source.clip = instance.windClip;
        source.volume = instance.effectVolume;
        source.time = Mathf.Min(instance.windSkip, instance.windClip.length - 0.1f);
        source.Play();
        instance.windFade = instance.StartCoroutine(FadeOut(source, seconds, 0.5f));
    }

    static System.Collections.IEnumerator FadeOut(AudioSource source, float seconds, float fade)
    {
        yield return new WaitForSeconds(Mathf.Max(0f, seconds - fade));
        float from = source.volume;
        for (float t = 0f; t < fade; t += Time.deltaTime)
        {
            source.volume = from * (1f - t / fade);
            yield return null;
        }
        source.Stop();
    }

    public static void Play(Id id, float volume = 1f, float pitch = 1f)
    {
        if (instance == null) return;
        int i = (int)id;
        if (Time.time - instance.lastPlayed[i] < 0.07f && instance.lastPlayed[i] > 0f) return; // yığılmasın
        instance.lastPlayed[i] = Time.time;

        AudioSource voice = instance.voices[instance.next];
        instance.next = (instance.next + 1) % instance.voices.Length;
        voice.pitch = id == Id.Win ? pitch : pitch * Random.Range(0.94f, 1.06f); // kazanma müziği perdesi bozulmasın
        voice.volume = volume * instance.effectVolume;
        voice.clip = instance.clips[i];
        voice.Play();
    }

    static float Sine(float t, float hz) { return Mathf.Sin(t * hz * Mathf.PI * 2f); }

    static float Fade(float u, float power) { return Mathf.Pow(1f - u, power) * Mathf.Clamp01(u * 60f); }

    // Sırayla çalan çan notaları; step: kaçıncı notadayız
    static float Bell(float t, float step, float[] notes)
    {
        int i = Mathf.Min((int)step, notes.Length - 1);
        float u = step - i;
        return (Sine(t, notes[i]) + Sine(t, notes[i] * 2f) * 0.3f) * 0.75f * Fade(Mathf.Clamp01(u), 1f);
    }

    // sample(t: saniye, u: 0..1 ilerleme)
    static AudioClip Make(float seconds, System.Func<float, float, float> sample)
    {
        int length = (int)(seconds * Rate);
        var data = new float[length];
        for (int i = 0; i < length; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate, i / (float)length), -1f, 1f);
        var clip = AudioClip.Create("sfx", length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 4 ölçülük özgün döngü: C - Am - F - G; bas, sekizlik çan arpeji ve kızak zili
    static AudioClip Music()
    {
        const float beat = 60f / 112f;
        float[][] chords =
        {
            new[] { 261.6f, 329.6f, 392f, 523.3f },
            new[] { 220f, 261.6f, 329.6f, 440f },
            new[] { 174.6f, 220f, 261.6f, 349.2f },
            new[] { 196f, 246.9f, 293.7f, 392f },
        };
        int[] arp = { 0, 2, 1, 3, 2, 1, 3, 2 };
        var random = new System.Random(3);

        return Make(beat * 16f, (t, u) =>
        {
            float beats = t / beat;
            int bar = Mathf.Min((int)(beats / 4f), 3);
            float[] chord = chords[bar];

            float inBeat2 = (beats % 2f) / 2f;           // bas: iki vuruşta bir
            float bass = Sine(t, chord[0] * 0.5f) * Mathf.Pow(1f - inBeat2, 1.5f) * Mathf.Clamp01(inBeat2 * 80f);

            float eighth = beats * 2f;
            int note = arp[(int)eighth % arp.Length];
            float inNote = eighth % 1f;
            float pluck = (Sine(t, chord[note] * 2f) + 0.25f * Sine(t, chord[note] * 4f))
                          * Mathf.Pow(1f - inNote, 3f) * Mathf.Clamp01(inNote * 40f);

            float off = (beats + 0.5f) % 1f;
            float jingle = ((float)random.NextDouble() * 2f - 1f) * Mathf.Pow(1f - off, 14f);

            return bass * 0.45f + pluck * 0.22f + jingle * 0.09f;
        });
    }
}
