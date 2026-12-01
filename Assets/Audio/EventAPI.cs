using UnityEngine;

public class EventAPI : MonoBehaviour
{
    public void OnStrengthCrack() {
        PlayRandomCrack();
        ShakeCamera(0);
    }
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public void PlayRandomCrack() {
        SoundManager.Instance.PlayRandomCrack();
    }

    public void ShakeCamera(float intensity) {
        CameraController.Instance.CameraImpulse(intensity);
    }
}
