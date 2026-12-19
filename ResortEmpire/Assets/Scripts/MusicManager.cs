using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(AudioSource))]
public class MusicManager : MonoBehaviour
{
    public static MusicManager Instance { get; private set; }

    [System.Serializable]
    public struct SceneMusic
    {
        public string sceneName;
        public AudioClip clip;
    }

    [SerializeField] private SceneMusic[] sceneMusic;
    [SerializeField, Range(0f, 1f)] private float volume = 0.4f;

    private AudioSource source;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        source = GetComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.volume = volume;

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        PlayForScene(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlayForScene(scene.name);
    }

    private void PlayForScene(string sceneName)
    {
        foreach (var entry in sceneMusic)
        {
            if (entry.sceneName != sceneName) continue;

            
            if (source.clip == entry.clip && source.isPlaying) return;

            source.clip = entry.clip;
            source.Play();
            return;
        }
    }
}