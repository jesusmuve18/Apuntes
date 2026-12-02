using System;
using System.Collections.Generic;
using UnityEngine;

namespace Totem
{
    /// <summary>Curvas de suavizado (entrada 0-1, salida 0-1, salvo el rebote de OutBack).</summary>
    public static class Ease
    {
        public static float Linear(float t)
        {
            return t;
        }

        public static float OutCubic(float t)
        {
            float u = 1f - t;
            return 1f - u * u * u;
        }

        public static float OutQuint(float t)
        {
            float u = 1f - t;
            return 1f - u * u * u * u * u;
        }

        public static float InOutSine(float t)
        {
            return 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI);
        }

        public static float InCubic(float t)
        {
            return t * t * t;
        }

        /// <summary>Se pasa un poco y vuelve (para "saltos" pequeños como el de las cifras).</summary>
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }

    /// <summary>
    /// Animaciones mínimas sin paquetes externos: cada una llama a <c>step(e)</c> con el progreso
    /// suavizado durante <c>duration</c> segundos de tiempo real (no le afecta Time.timeScale).
    /// Si el objeto dueño se destruye, la animación se descarta sola.
    /// </summary>
    public class Tween : MonoBehaviour
    {
        private class Job
        {
            public UnityEngine.Object Owner;
            public float Delay;
            public float Duration;
            public float Elapsed;
            public Func<float, float> Curve;
            public Action<float> Step;
            public Action Done;
        }

        private static Tween runner;
        private readonly List<Job> jobs = new List<Job>();
        private readonly List<Job> adding = new List<Job>();

        private static Tween Runner
        {
            get
            {
                if (runner == null)
                {
                    var go = new GameObject("Animaciones");
                    DontDestroyOnLoad(go);
                    runner = go.AddComponent<Tween>();
                }
                return runner;
            }
        }

        /// <summary>Anima de 0 a 1. Si el dueño ya tenía animaciones, siguen (usa <see cref="Kill"/> para pararlas).</summary>
        public static void Run(UnityEngine.Object owner, float duration, Func<float, float> curve, Action<float> step,
            float delay = 0f, Action done = null)
        {
            if (owner == null || step == null) return;
            var job = new Job
            {
                Owner = owner,
                Delay = Mathf.Max(0f, delay),
                Duration = Mathf.Max(0.0001f, duration),
                Curve = curve ?? Ease.OutCubic,
                Step = step,
                Done = done,
            };
            // El primer fotograma ya queda en el estado inicial (evita un parpadeo antes del retardo).
            step(job.Curve(0f));
            Runner.adding.Add(job);
        }

        /// <summary>Para las animaciones de este dueño (sin llevarlas al final).</summary>
        public static void Kill(UnityEngine.Object owner)
        {
            if (runner == null) return;
            runner.jobs.RemoveAll(j => j.Owner == owner);
            runner.adding.RemoveAll(j => j.Owner == owner);
        }

        private void Update()
        {
            if (adding.Count > 0)
            {
                jobs.AddRange(adding);
                adding.Clear();
            }
            float dt = Time.unscaledDeltaTime;
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                Job j = jobs[i];
                if (j.Owner == null)
                {
                    jobs.RemoveAt(i);
                    continue;
                }
                if (j.Delay > 0f)
                {
                    j.Delay -= dt;
                    continue;
                }
                j.Elapsed += dt;
                float t = Mathf.Clamp01(j.Elapsed / j.Duration);
                j.Step(j.Curve(t));
                if (t >= 1f)
                {
                    jobs.RemoveAt(i);
                    if (j.Done != null) j.Done();
                }
            }
        }

        // --- Atajos para la interfaz -------------------------------------------------------------

        /// <summary>Aparece con fundido y subiendo un poco desde abajo.</summary>
        public static void FadeUp(RectTransform rt, float delay = 0f, float distance = 36f, float duration = 0.45f)
        {
            if (rt == null) return;
            CanvasGroup g = GroupOf(rt);
            Vector2 end = rt.anchoredPosition;
            Vector2 start = end - new Vector2(0f, distance);
            Run(rt, duration, Ease.OutCubic, e =>
            {
                g.alpha = e;
                rt.anchoredPosition = Vector2.Lerp(start, end, e);
            }, delay);
        }

        /// <summary>Pequeño salto de escala (1 → <paramref name="peak"/> → 1).</summary>
        public static void Pop(Transform t, float peak = 1.12f, float duration = 0.42f)
        {
            if (t == null) return;
            Kill(t);
            Run(t, duration, Ease.Linear, e =>
            {
                // Sube rápido y se asienta con un rebote suave.
                float s = e < 0.3f
                    ? Mathf.Lerp(1f, peak, Ease.OutCubic(e / 0.3f))
                    : Mathf.LerpUnclamped(peak, 1f, Ease.OutBack((e - 0.3f) / 0.7f));
                t.localScale = new Vector3(s, s, 1f);
            });
        }

        /// <summary>Fundido de un grupo hasta <paramref name="to"/>; al acabar llama a <paramref name="done"/>.</summary>
        public static void Fade(CanvasGroup g, float to, float duration = 0.3f, Action done = null)
        {
            if (g == null) return;
            Kill(g);
            float from = g.alpha;
            Run(g, duration, Ease.OutCubic, e => g.alpha = Mathf.Lerp(from, to, e), 0f, done);
        }

        public static CanvasGroup GroupOf(Component c)
        {
            CanvasGroup g = c.GetComponent<CanvasGroup>();
            if (g == null) g = c.gameObject.AddComponent<CanvasGroup>();
            return g;
        }
    }
}
