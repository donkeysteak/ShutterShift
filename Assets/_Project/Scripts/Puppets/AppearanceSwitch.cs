using System.Collections;
using UnityEngine;

namespace ShutterShift.Puppets
{
    /// <summary>
    /// Switches between two independently rigged puppets at a shared root during a white flash
    /// (child → kodama, woman → wraith). Keeps position and approach progress so staging holds.
    /// No trigger of its own: the story calls <see cref="Play"/>.
    /// </summary>
    public class AppearanceSwitch : MonoBehaviour
    {
        [Min(0.05f)] public float duration = 0.7f;
        [Tooltip("Optional screen flash (a full-screen white UI image) that follows the puppet flash.")]
        public CanvasGroup screenFlash;
        [Range(0f, 1f)] public float screenFlashPeak = 0.6f;

        public IEnumerator Play(Puppet from, Puppet to)
        {
            if (to == null) yield break;
            float half = duration * 0.5f;
            if (from != null && from.gameObject.activeInHierarchy)
            {
                for (float t = 0; t < half; t += Time.deltaTime)
                {
                    float k = t / half;
                    from.flash = k;
                    from.tremble = k;
                    if (screenFlash) screenFlash.alpha = k * screenFlashPeak;
                    yield return null;
                }
                to.ResetPuppet();
                to.CopyStaging(from);
                from.gameObject.SetActive(false);
            }
            else
            {
                to.ResetPuppet();
            }
            to.gameObject.SetActive(true);
            for (float t = 0; t < half; t += Time.deltaTime)
            {
                float k = 1f - t / half;
                to.flash = k;
                if (screenFlash) screenFlash.alpha = k * screenFlashPeak;
                yield return null;
            }
            to.flash = 0f;
            to.tremble = 0f;
            if (from) { from.flash = 0f; from.tremble = 0f; }
            if (screenFlash) screenFlash.alpha = 0f;
        }
    }
}
