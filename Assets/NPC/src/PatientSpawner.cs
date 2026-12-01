using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UIElements;

public class PatientSpawner : MonoBehaviour
{   
    public Vector3 buttonOffset;
    public GameObject patientPrefab;
    public Transform spawnPivot;
    [Range(0.05f, 1f)] public float fadeTime;

    public bool activePatient {get; private set;}
    public Tile owningTile;
    private BoxCollider coll;
    private Patient patient;
    private UIDocument adjustmentButtonPivot;
    private Action onRelease;
    private VisualElement adjustmentButton;
    private Tweener upDownTween;

    private void Start()
    {
        spawnPivot = transform.Find("patient_pivot");
        adjustmentButtonPivot = transform.Find("button_pivot").GetComponent<UIDocument>();
        coll = GetComponent<BoxCollider>();

        if (adjustmentButton == null) {
            adjustmentButton = adjustmentButtonPivot.rootVisualElement.Q<VisualElement>("adjustment-button");
            adjustmentButton.SetEnabled(false);
            upDownTween = adjustmentButtonPivot.transform.DOLocalMoveY(2.3f, 1f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
        }

        if (patient == null) {
            activePatient = false;
            patient = GetComponentInChildren<Patient>();
            // patient = Instantiate(patientPrefab, Vector3.down * 10, Quaternion.identity, spawnPivot).GetComponent<Patient>();
            patient.transform.localRotation = Quaternion.identity;
            patient.transform.localScale = Vector3.one;
            patient.SetData(NPCFactory.Instance.GeneratePatientData());
            PlayspaceService.DitherFadeObject(patient.transform, 0f, 0f, () => patient.gameObject.SetActive(false));
        }
    }

    public void SetReleaseAction(Action a) {
        onRelease = a;
    }

    public void ShowPatientGameStats() {
        // TODO: Turn the arrow above the patient into a UI popup that displays
        // the minigame, difficulty, reject, and adjust button
    }

    /// <summary>
    /// Attempt to spawn a patient at this spawn point. Returns the success of the spawn.
    /// </summary>
    public bool TrySpawnPatient(string animationName, float target) {
        if (activePatient) { return false; }

        patient.SetData(NPCFactory.Instance.GeneratePatientData());
        activePatient = true;
        coll.enabled = true;
        patient.transform.localPosition = Vector3.zero;
        patient.gameObject.SetActive(true);
        patient.PlayAnimationClip(animationName, 0f);

        if (owningTile.visible) {
            transform.DOPunchScale(Vector3.one * 0.05f, 0.75f, 2);
            SoundManager.Instance.PlaySpawnSound();
            PlayspaceService.DitherFadeObject(patient.transform, target, fadeTime, () => {
                adjustmentButton.SetEnabled(true);
            });
        } else {
            PlayspaceService.DitherFadeObject(patient.transform, 0, 0f, () => {
                adjustmentButton.SetEnabled(true);
            });
        }

        
        return true;
    }

    /// <summary>
    /// Attempt to remove the patient at this point, if there is one.
    /// </summary>
    public bool TryRemovePatient(string animationName) {
        if (!activePatient) { return false; }

        coll.enabled = false;
        adjustmentButton.SetEnabled(false);
        patient.PlayAnimationClip(animationName, 0.1f);
        PlayspaceService.DitherFadeObject(patient.transform, 0f, fadeTime, () => {
            activePatient = false;
            onRelease?.Invoke();
            patient.gameObject.SetActive(false);
        });

        return true;
    }

    void LateUpdate()
    {
        if (activePatient){
            // 1. Get the target position to look at (the camera's position)
            Vector3 targetPosition = Camera.main.transform.position;

            // 2. Flatten the target position to the same height (Y) as the UI anchor.
            // This locks the rotation strictly to the vertical axis.
            targetPosition.y = adjustmentButtonPivot.transform.position.y;

            // 3. Make the object look at this flattened target position
            // Note: If your UI canvas is backwards, swap the order: (transform.position * 2) - targetPosition
            adjustmentButtonPivot.transform.LookAt((adjustmentButtonPivot.transform.position * 2) - targetPosition);
        }
    }

    public void ToggleOutline(bool status) {
        PlayspaceService.Instance.UpdateOutline(patient.transform, status, Color.white);
    }

    public NPCStats GetPatientStats() {
        return patient.GetStats();
    }
    
    public Patient GetPatient() {
        return patient;
    }
}
