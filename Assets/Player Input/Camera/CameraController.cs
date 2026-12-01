using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using DG.Tweening;
using System.Collections;
using System.Collections.Generic;

public class CameraController : MonoBehaviour
{
    private static CameraController instance = null;
    public static CameraController Instance {get {return instance;} }

    [System.Serializable]
    public struct CameraPose
    {
        public Vector3 position;
        public float orthoSize;
        public CameraPose(Vector3 pos, float o) {
            position = pos;
            orthoSize = o;
        }
    }

    [Header("References")]
    public CinemachineCamera vCam;
    public Transform frontRoomTarget; // The location the camera should lock too when focused on the room
    public Transform backRoomTarget; 
    public Transform adjustmentTarget; // The location the camera should zoom to when adjustments are happening

    [Space(15)][Header("Params")]
    [Range(0f, 2f)] public float transitionDuration;
    public Vector2 swayAnchor; // x - horizontal; y - vertical
    public float swaySpeed;
    public Vector2 swayStrength; // x - horizontal; y - vertical
    public float tableFocusOrthoOffset = 2;

    private CinemachineOrbitalFollow followCam;
    private CinemachineHardLookAt lookCam;
    private CinemachineBasicMultiChannelPerlin cameraNoise;
    private CinemachineImpulseSource cameraImpulse;
    private float _mgZoomWeight = 0;
    private bool _mgZoomEnforced = false;
    private Sequence _currentBlendSequence;
    private Dictionary<RoomType, CameraPose> cameraPoses = new();

    void Awake()
    {
        if (instance == null) { instance = this; }
        followCam = vCam.GetComponent<CinemachineOrbitalFollow>();
        lookCam = vCam.GetComponent<CinemachineHardLookAt>();
        cameraNoise = vCam.GetComponent<CinemachineBasicMultiChannelPerlin>();
        cameraImpulse = vCam.GetComponent<CinemachineImpulseSource>();
        cameraPoses[RoomType.Front] = new CameraPose(
            frontRoomTarget.transform.position,
            vCam.Lens.OrthographicSize
        );
        cameraPoses[RoomType.Adjustment] = new CameraPose(
            backRoomTarget.transform.position,
            3.5f
        );

        vCam.Target.TrackingTarget.transform.position = frontRoomTarget.transform.position;
    }

    void OnEnable()
    {
        MinigameService.Instance.onRoomTransition += SwapCameras;
    }
    void OnDisable()
    {
        MinigameService.Instance.onRoomTransition -= SwapCameras;
    }

    /// <summary>
    /// Applies a momentary impulse shake to the camera
    /// </summary>
    public void CameraImpulse(float i) {
        cameraImpulse.GenerateImpulse();
    }

    /// <summary>
    /// Change the priority of the camera to swap between them
    /// </summary>
    public void SwapCameras(RoomType type) {
        // Kill any currently running blend sequence so they don't fight
        _currentBlendSequence?.Kill();

        // Build a parallel tween sequence for position, rotation, and orthographic size
        _currentBlendSequence = DOTween.Sequence();

        _currentBlendSequence.Join(
            vCam.Target.TrackingTarget.transform.DOMove(cameraPoses[type].position, transitionDuration).SetEase(Ease.OutSine)
        );

        _currentBlendSequence.Join(
            DOTween.To(
                () => vCam.Lens.OrthographicSize,
                x => {
                    vCam.Lens.OrthographicSize = x;
                },
                cameraPoses[type].orthoSize,
                transitionDuration
            ).SetEase(Ease.OutSine)
        );
    }

    /// <summary>
    /// Execute the coroutine that will enforce zoom
    /// </summary>
    public void StartMinigameCameraBehavior() {
        _mgZoomWeight = 0;
        _mgZoomEnforced = true;
        StartCoroutine(ForceZoomRoutine());
    }

    public void EndMinigameCameraBehavior() {
        _mgZoomEnforced = false;
        Vector3 lookOffset = lookCam.LookAtOffset;
        DOVirtual.Float(0, 1, 1.5f, (x) => {
            lookCam.LookAtOffset = Vector3.Lerp(lookOffset, Vector3.zero, x);
        })
        .SetEase(Ease.OutQuart);
    }

    public void SetCameraNoiseAmplitude(float val) {
        cameraNoise.AmplitudeGain = val;
    }

    public void SetMgZoomWeight(float val) {
        _mgZoomWeight = val;
    }

    /// <summary>
    /// Slowly force the camera to the zoom level passed in. The flag should be toggled when
    /// this forcing wants to be ended
    /// </summary>
    private IEnumerator ForceZoomRoutine() {
        float baseOrthoSize = cameraPoses[RoomType.Adjustment].orthoSize;
        float finalOrthoSize = cameraPoses[RoomType.Adjustment].orthoSize - tableFocusOrthoOffset;
        Vector3 fullOffset = adjustmentTarget.position + (Vector3.up * 0.5f) - cameraPoses[RoomType.Adjustment].position;
        while (_mgZoomEnforced) {
            lookCam.LookAtOffset = Vector3.Lerp(Vector3.zero, fullOffset, _mgZoomWeight);
            vCam.Lens.OrthographicSize = Mathf.Lerp(baseOrthoSize, finalOrthoSize, _mgZoomWeight);
            yield return new WaitForSeconds(0.025f);
        }
        yield return null;
    }
}
