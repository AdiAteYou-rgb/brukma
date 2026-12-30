using System;
using UnityEngine;

namespace RoadTrip.Vehicle
{
    [Serializable]
    public sealed class RadioStationEntry
    {
        public string stationName = "Station";
        public bool isFm = true;
        [Range(88f, 108f)] public float frequencyMhz = 94.5f;
        public AudioClip[] playlistClips = Array.Empty<AudioClip>();
        public string[] trackTitles = Array.Empty<string>();
        public bool playFromStartOnFirstTune = true;
        [Tooltip("Used when playlistClips is empty: 0=Desert Wave, 1=Highway Jazz, 2=East Bloc AM Weather")]
        public int fallbackSynthPreset = -1;
    }

    /// <summary>
    /// Shared catalog of FM/AM radio stations and ordered AudioClip playlists for all car radios.
    /// </summary>
    [CreateAssetMenu(fileName = "RadioStationDatabase", menuName = "RoadTrip/Vehicle/Radio Station Database")]
    public sealed class RadioStationDatabase : ScriptableObject
    {
        [SerializeField] private RadioStationEntry[] stations = Array.Empty<RadioStationEntry>();

        public RadioStationEntry[] Stations => stations;

        public void Configure(RadioStationEntry[] entries)
        {
            stations = entries ?? Array.Empty<RadioStationEntry>();
        }
    }
}
