using BusJam.Core.Events;
using BusJam.Core.Logic;
using BusJam.Game.Presentation;
using UnityEngine;

namespace BusJam.Game.Audio
{
    /// <summary>
    /// Plays sounds by listening to the EventBus (Observer). Nothing in the game references this class:
    /// remove the component and the game runs silently; leave a clip empty and that sound is skipped.
    /// The bootstrapper only hands it the EventBus.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        [Header("Clips (any can be left empty)")]
        [SerializeField] private AudioClip passengerTap;
        [SerializeField] private AudioClip invalidTap;
        [SerializeField] private AudioClip passengerSeated;
        [SerializeField] private AudioClip busDepart;
        [SerializeField] private AudioClip busArrive;
        [SerializeField] private AudioClip win;
        [SerializeField] private AudioClip fail;
        [SerializeField] private AudioClip music;

        [Header("Mix")]
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.8f;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.35f;
        [Tooltip("Random pitch change for repeated sounds so they do not sound identical.")]
        [Range(0f, 0.3f)] [SerializeField] private float pitchVariation = 0.08f;
        [Tooltip("Seated sound rises a little with each seat (0, 1, 2).")]
        [SerializeField] private float seatPitchStep = 0.12f;
        [SerializeField] private int voices = 6;

        private AudioSource[] _sources;
        private AudioSource _music;
        private int _next;
        private EventBus _events;

        private void Awake()
        {
            _sources = new AudioSource[Mathf.Max(1, voices)];
            for (int i = 0; i < _sources.Length; i++)
            {
                _sources[i] = gameObject.AddComponent<AudioSource>();
                _sources[i].playOnAwake = false;
            }

            if (music != null)
            {
                _music = gameObject.AddComponent<AudioSource>();
                _music.clip = music;
                _music.loop = true;
                _music.volume = musicVolume;
                _music.Play();
            }
        }

        /// <summary>Starts listening. Called once by the bootstrapper.</summary>
        public void Bind(EventBus events)
        {
            Unbind();
            _events = events;
            _events.Subscribe<PassengerExitedGrid>(OnPassengerTap);
            _events.Subscribe<PassengerTapRejected>(OnInvalidTap);
            _events.Subscribe<PassengerSeated>(OnSeated);
            _events.Subscribe<BusDriveOffStarted>(OnBusDepart);
            _events.Subscribe<BusPulledIn>(OnBusArrive);
            _events.Subscribe<LevelResultShown>(OnResult);
        }

        private void Unbind()
        {
            if (_events == null) return;
            _events.Unsubscribe<PassengerExitedGrid>(OnPassengerTap);
            _events.Unsubscribe<PassengerTapRejected>(OnInvalidTap);
            _events.Unsubscribe<PassengerSeated>(OnSeated);
            _events.Unsubscribe<BusDriveOffStarted>(OnBusDepart);
            _events.Unsubscribe<BusPulledIn>(OnBusArrive);
            _events.Unsubscribe<LevelResultShown>(OnResult);
            _events = null;
        }

        private void OnDestroy() => Unbind();

        private void OnPassengerTap(PassengerExitedGrid e) => Play(passengerTap, RandomPitch());
        private void OnInvalidTap(PassengerTapRejected e) => Play(invalidTap, 1f);
        private void OnSeated(PassengerSeated e) => Play(passengerSeated, 1f + e.Seat * seatPitchStep);
        private void OnBusDepart(BusDriveOffStarted e) => Play(busDepart, RandomPitch());
        private void OnBusArrive(BusPulledIn e) => Play(busArrive, RandomPitch());
        private void OnResult(LevelResultShown e) => Play(e.Won ? win : fail, 1f);

        private float RandomPitch() => 1f + Random.Range(-pitchVariation, pitchVariation);

        private void Play(AudioClip clip, float pitch)
        {
            if (clip == null) return;
            var source = _sources[_next];
            _next = (_next + 1) % _sources.Length;
            source.pitch = pitch;
            source.PlayOneShot(clip, sfxVolume);
        }
    }
}
