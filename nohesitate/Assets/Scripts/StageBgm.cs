using UnityEngine;

public class StageBgm : MonoBehaviour
{
    [Header("이 씬에서 재생할 BGM")]
    [SerializeField] private AudioClip stageBgmClip;
    [SerializeField] private bool loop = true;

    private void Start()
    {
        if (stageBgmClip == null) return;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayBGM(stageBgmClip, loop);
        }
    }
}