using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Bir modeli klibin istenen anındaki pozuna getirir (stepped animasyonlar bunu kullanır).
// AnimationClip.SampleAnimation Generic kliplerde yalnız editörde çalışıyor, build'de poz değişmiyordu;
// aynı işi burada elle yürütülen bir PlayableGraph yapar.
public class ClipPose : MonoBehaviour
{
    private PlayableGraph graph;
    private AnimationPlayableOutput output;
    private AnimationClipPlayable playable;
    private AnimationClip current;

    public static void Sample(GameObject model, AnimationClip clip, float time)
    {
        if (!model.TryGetComponent(out ClipPose pose)) pose = model.AddComponent<ClipPose>();
        pose.Pose(clip, time);
    }

    void Pose(AnimationClip clip, float time)
    {
        if (!graph.IsValid())
        {
            if (!TryGetComponent(out Animator animator)) animator = gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // menü sahnesi ana kameranın dışında
            graph = PlayableGraph.Create("ClipPose");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            output = AnimationPlayableOutput.Create(graph, "poz", animator);
        }
        if (clip != current)
        {
            if (playable.IsValid()) playable.Destroy();
            current = clip;
            playable = AnimationClipPlayable.Create(graph, clip);
            output.SetSourcePlayable(playable);
        }
        playable.SetTime(time);
        graph.Evaluate();
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }
}
