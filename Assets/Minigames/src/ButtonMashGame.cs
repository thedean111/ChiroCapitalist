using System.Collections;
using DG.Tweening;
using UnityEditor.VersionControl;
using UnityEngine;
using UnityEngine.UIElements;

public class ButtonMashGame : BaseMinigame
{   
    public Material meterMat;
    [Header("Game Scaling")]
    [Range(1, 50)] public int updateSteps = 10;
    [Range(0.1f, 10)] public float requiredTimeInRegion = 2;
    [Range(0, 1)] public float clickAmount;
    public AnimationCurve statToSize;
    public AnimationCurve deductionAmount;
    public AnimationCurve deductionSpeed;


    [Header("Feedback")]
    [Range(0f, 1f)] public float punchStrength;
    [Range(0f, 1f)] public float punchTime;
    public float fadeDuration = 0.25f;
    public AnimationCurve cameraShakeCurve;
    public Vector2 cameraZoomLimits;
    public AnimationCurve cameraZoomCurve;

    private bool _gameComplete = true;
    private float _timeInCompleteRegion;
    private bool _enteredCompleteRegion = false;
    private bool _firstClick = false;
    private Tweener _weightTween;
    private Tweener _iconScaleTween;
    private Sequence _iconPulseTween;
    private Tweener _iconOpacityTween;
    private Tweener _iconRotateTween;
    private float _weight;
    private VisualElement iconTip;
    private Label tipText;

    private readonly int SpineFillId = Shader.PropertyToID("_SpineFill");
    private readonly int OutlineFillId = Shader.PropertyToID("_OuterFill");
    private readonly int TargetBoundsId = Shader.PropertyToID("_TargetBounds");

    protected override void OnEnable()
    {
        iconTip = minigameUI.rootVisualElement.Q<VisualElement>("button-mash-instruction");
        tipText = minigameUI.rootVisualElement.Q<Label>("button-mash-instruction-text");
        _iconScaleTween = DOVirtual.Float(1f, 0.9f, 0.08f, (x) => {
            iconTip.style.scale = new StyleScale(new Scale(new Vector3(x, x, x)));
        }).SetEase(Ease.Linear).SetLoops(-1, LoopType.Yoyo).Pause();
        _iconOpacityTween = DOVirtual.Float(1f, 0.8f, 0.5f, (x) => {
            iconTip.style.opacity = x;
        }).SetEase(Ease.Linear).SetLoops(-1, LoopType.Yoyo).Pause();
        _iconPulseTween = DOTween.Sequence()
            .Append(DOVirtual.Float(1f, 0.9f, 0.13f, x => iconTip.style.scale = new StyleScale(new Scale(new Vector3(x, x, x)))).SetEase(Ease.Linear))
            .Append(DOVirtual.Float(0.9f, 1f, 0.13f, x => iconTip.style.scale = new StyleScale(new Scale(new Vector3(x, x, x)))).SetEase(Ease.Linear))
            .Append(DOVirtual.Float(1f, 0.9f, 0.13f, x => iconTip.style.scale = new StyleScale(new Scale(new Vector3(x, x, x)))).SetEase(Ease.Linear))
            .Append(DOVirtual.Float(0.9f, 1f, 0.13f, x => iconTip.style.scale = new StyleScale(new Scale(new Vector3(x, x, x)))).SetEase(Ease.Linear))
            .AppendInterval(0.6f) // Delay between sets of two pulses
            .SetLoops(-1, LoopType.Restart)
            .Pause();
        _iconRotateTween = DOVirtual.Float(-4f, 4f, 0.2f, (angle) => {
            iconTip.style.rotate = new StyleRotate(new Rotate(angle));
        }).SetEase(Ease.Linear).SetLoops(-1, LoopType.Yoyo).Pause();
        base.OnEnable();
    }

    public override void OpenGame(Patient patient)
    {
        base.OpenGame(patient);

        _doctorAnim.SetFloat("strengthValue", 0);
        _patientAnim.SetFloat("strengthValue", 0);

        tipText.text = "Click to Start!";
        _iconPulseTween.Restart();
        _iconOpacityTween.Restart();

        // Configure the initial state of the meter based on difficulty and skills
        meterMat.SetFloat(SpineFillId, 0);
        meterMat.SetFloat(OutlineFillId, 0);
        meterMat.SetVector(TargetBoundsId, new Vector2(1.0f - statToSize.Evaluate(stats.n_strength), 1.0f));
        CameraController.Instance.SetMgZoomWeight(0);

        // When this flag is set to true the coroutine will finish
        _gameComplete = false;
        _enteredCompleteRegion = false;
        _firstClick = false;
        StartCoroutine(MeterDeductionCoroutine());
    }

    public override void CompleteGame()
    {
        CameraController.Instance.SetCameraNoiseAmplitude(0);
        minigameUI.rootVisualElement.SetEnabled(false);
        _canInteract = false;
        _iconScaleTween.Pause();
        _iconRotateTween.Pause();
        if (score != 0) {
            _weight = 0;
            _weightTween = DOTween.To(() => _weight, x => _weight = x, 1f, fadeDuration).OnUpdate(() => {
                CameraController.Instance.SetMgZoomWeight(cameraZoomCurve.Evaluate(_weight));
            }).OnComplete(() => {
                base.CompleteGame();
            });
        } else {
            base.CompleteGame();
            _weight = 0;
        }

        _gameComplete = true;
        
    }

    protected override void Update() {
        if (_gameComplete) {
            return;
        }

        base.Update();

        if (IsWithinThreshold()) {
            if (!_enteredCompleteRegion) {
                _enteredCompleteRegion = true;
                _timeInCompleteRegion = Time.time;
            } else {
                float delta = Time.time - _timeInCompleteRegion;
                _weight = delta / requiredTimeInRegion;
                meterMat.SetFloat(OutlineFillId, _weight);
                CameraController.Instance.SetCameraNoiseAmplitude(cameraShakeCurve.Evaluate(_weight));
                if (delta > requiredTimeInRegion) {
                    score = timeScoreScaling.Evaluate(Mathf.Clamp(Time.time - _startTime, 0, worstCaseTime) / worstCaseTime);
                    CompleteGame();
                }
            }

        } else if (_enteredCompleteRegion) {
            _weightTween?.Kill();
            _weightTween = DOTween.To(() => _weight, x => _weight = x, 0f, fadeDuration).OnUpdate(() => {
                CameraController.Instance.SetCameraNoiseAmplitude(cameraShakeCurve.Evaluate(_weight));
                meterMat.SetFloat(OutlineFillId, _weight);

            });
            _enteredCompleteRegion = false;
        }
    }

    public override void OnClick() {
        if (!_canInteract) { return; }

        if (!_firstClick) {
            _iconPulseTween.Pause();
            _iconOpacityTween.Pause();
            iconTip.style.opacity = 100;
            tipText.text = "MASH!";
            _iconScaleTween.Restart();
            _iconRotateTween.Restart();
            _firstClick = true;
            OnFirstClick();
        }
        
        float start = meterMat.GetFloat(SpineFillId);
        SoundManager.Instance.PlayStrengthClick(start);
        float targ = Mathf.Clamp01(start + clickAmount);
        DOVirtual.Float(start, targ, 0.5f, (x) => {
            meterMat.SetFloat(SpineFillId, x);

        });

    }

    private IEnumerator MeterDeductionCoroutine() {
        while (!_gameComplete) {
            float val = meterMat.GetFloat(SpineFillId) - (deductionAmount.Evaluate(stats.n_strength) / updateSteps);
            meterMat.SetFloat(SpineFillId, val);
            _doctorAnim.SetFloat("strengthValue", val);
            _patientAnim.SetFloat("strengthValue", val);
            yield return new WaitForSeconds(deductionSpeed.Evaluate(stats.n_strength) / updateSteps);
        }

        yield return null;
    }

    private bool IsWithinThreshold() {
        float v = meterMat.GetFloat(SpineFillId);
        Vector2 bnds = meterMat.GetVector(TargetBoundsId);
        return (v >= bnds.x) && (v <= bnds.y);
    }
}