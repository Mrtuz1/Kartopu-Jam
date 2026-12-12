using UnityEngine;

// Bütün sesler kodla üretilir (ses dosyası yok): kısa efektler ve oyun ilerledikçe hızlanan bir müzik döngüsü.
// Genel ses düzeyi ayarlar menüsünden gelir (AudioListener.volume).
public class Sfx : MonoBehaviour
{
    public enum Id { Merge, Thud, Crunch, Hit, Dash, Rumble, Charge, Smash, TierUp, Win }

    [SerializeField, Range(0f, 1f)] private float effectVolume = 0.8f;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.3f;

    private const int Rate = 22050;
    private static Sfx instance;

    private AudioClip[] clips;
    private readonly AudioSource[] voices = new AudioSource[10];
    private float[] lastPlayed;
    private AudioSource music;
    private int next;

    void Awake()
    {
        instance = this;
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

        music = gameObject.AddComponent<AudioSource>();
        music.clip = Music();
        music.loop = true;
        music.volume = musicVolume;
        music.Play();
    }

    // Oyun hızlandıkça müzik de hızlanır
    void Update()
    {
        GameProgress progress = GameProgress.Instance;
        if (progress == null) return;
        float pitch = 1f + (progress.Step - 1) * 0.045f;
        float volume = musicVolume;
        if (progress.State == GameProgress.Phase.Boss) pitch = 1.3f;
        if (progress.State == GameProgress.Phase.Won) volume = 0f;
        music.pitch = Mathf.MoveTowards(music.pitch, pitch, Time.unscaledDeltaTime * 0.08f);
        music.volume = Mathf.MoveTowards(music.volume, volume, Time.unscaledDeltaTime * 0.5f);
    }

    public static void Play(Id id, float volume = 1f, float pitch = 1f)
    {
        if (instance == null) return;
        int i = (int)id;
        if (Time.time - instance.lastPlayed[i] < 0.07f && instance.lastPlayed[i] > 0f) return; // yığılmasın
        instance.lastPlayed[i] = Time.time;

        AudioSource voice = instance.voices[instance.next];
        instance.next = (instance.next + 1) % instance.voices.Length;
        voice.pitch = pitch * Random.Range(0.94f, 1.06f);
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
