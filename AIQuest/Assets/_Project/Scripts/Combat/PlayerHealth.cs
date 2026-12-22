using System;
using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// The player's health. Owned by game code (never by the LLM). Forgiving for the demo: at zero
    /// the player is "knocked down", health refills and the fight carries on; the count is logged.
    /// The hit sphere sits at the head.
    /// </summary>
    public class PlayerHealth : MonoBehaviour
    {
        const string Tag = "[Combat]";
        public static PlayerHealth Instance { get; private set; }

        public int MaxHealth = 8;
        public float HitRadius = 0.25f;
        public AudioClip HurtClip;

        public int Health { get; private set; }
        public int Knockdowns { get; private set; }
        public event Action KnockedDown;

        AudioSource _audio;

        void Awake()
        {
            Instance = this;
            Health = MaxHealth;
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 0f;
            _audio.playOnAwake = false;
            if (HurtClip == null) HurtClip = Story.ProceduralSfx.Hit();
        }

        public Vector3 HeadPosition => Camera.main != null ? Camera.main.transform.position : transform.position;

        public void Damage(int amount, string source)
        {
            Health -= amount;
            Debug.Log($"{Tag} player hit by {source}: health {Mathf.Max(0, Health)}/{MaxHealth}");
            if (ScreenFx.Instance != null) ScreenFx.Instance.Hurt();
            if (HurtClip != null) _audio.PlayOneShot(HurtClip, 0.8f);
            Haptics.Pulse(Core.Hand.Left, 0.5f, 0.15f);
            Haptics.Pulse(Core.Hand.Right, 0.5f, 0.15f);
            if (Health <= 0)
            {
                Knockdowns++;
                Health = MaxHealth;
                Debug.Log($"{Tag} player knocked down ({Knockdowns}); health refilled");
                if (ScreenFx.Instance != null) ScreenFx.Instance.Daze(1.5f);
                KnockedDown?.Invoke();
            }
        }
    }
}
