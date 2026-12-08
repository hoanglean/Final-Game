using UnityEngine;
using UnityEngine.SceneManagement;

namespace OooAdventure
{
    static class BackgroundMusic
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= LoadLocalTrack;
            SceneManager.sceneLoaded += LoadLocalTrack;
        }

        static void LoadLocalTrack(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Background Music" || !root.TryGetComponent<AudioSource>(out var player) || !player.clip)
                    continue;

                string trackName = player.clip.name switch
                {
                    "Home - A Way Back" => "Theme - Once Upon a Time",
                    "Chapter 01 - Snowfall" => "Forest - Under The Great Tree (Extended)",
                    "Chapter 02 - Clockworks" => "Arcade - Battle Network",
                    "Chapter 03 - Hollow Village" => "Dungeon - Abandoned Site",
                    "Boss - Broken Hours" => "Boss - The Last Twilight",
                    _ => null
                };

                if (trackName != null && Resources.Load<AudioClip>("TheoAllen/" + trackName) is AudioClip clip && clip)
                {
                    player.clip = clip;
                    player.Play();
                }
                return;
            }
        }
    }
}
