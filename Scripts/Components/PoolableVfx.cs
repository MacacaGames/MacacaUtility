using System;
using System.Collections;
using UnityEngine;

public abstract class PoolableVfx : PoolableObject
{
    [SerializeField] bool isReusableWhenPlaying = true;
    [SerializeField] private float delayRecoverTime = 0;
    private bool isDetecting;
    private bool _isRecovering;
    protected bool CanPlay => !_isRecovering && (poolKey == 0 || IsCurrentLease(LeaseGeneration));
    private ulong _playGeneration;
    protected ulong PlayGeneration => _playGeneration;
    private Coroutine _recoveryTimer;
    private Coroutine _disableRecovery;
    private CoroutineManager _disableRunner;

    public bool isUsedInThisFrame { get; private set; }
    public Action OnVfxStart;
    public Action OnVfxLeave;
    private bool isForceRecoverByTime => delayRecoverTime > 0;

    // Capture immediately after Play, before yielding. A raw component may later
    // belong to a different borrower, whereas this handle always describes this play.
    public readonly struct Playback
    {
        private readonly PoolableVfx _vfx;
        private readonly ulong _lease;
        private readonly ulong _play;
        internal Playback(PoolableVfx vfx)
        {
            _vfx = vfx;
            _lease = vfx.LeaseGeneration;
            _play = vfx._playGeneration;
        }
        public bool IsCurrent => _vfx != null && _vfx.isDetecting &&
            _vfx.LeaseGeneration == _lease && _vfx._playGeneration == _play &&
            (_vfx.poolKey == 0 || _vfx.IsCurrentLease(_lease));
        public bool IsPlaying => IsCurrent && _vfx.IsVfxPlaying();
        public PoolableVfx Instance => IsCurrent ? _vfx : null;
        public void Recover()
        {
            if (IsCurrent)
                _vfx.RecoverSelf();
        }
    }

    public Playback CapturePlayback() => new Playback(this);

    public virtual void Play()
    {
        if (!CanPlay)
            return;
        if (ObjectPoolManager.TryGetExistingObjectPool(this, out var pool))
            pool.CancelDelayedRecovery(this);
        CancelRecoveryJobs();
        _playGeneration++;
        isDetecting = true;
        isUsedInThisFrame = true;
        var playback = CapturePlayback();
        OnVfxStart?.Invoke();
        if (!playback.IsCurrent)
            return;
        PlayVfx();
        if (playback.IsCurrent && isForceRecoverByTime)
            _recoveryTimer = StartCoroutine(RecoverAfterDelay(playback));
    }

    private IEnumerator RecoverAfterDelay(Playback playback)
    {
        yield return Yielders.GetWaitForSeconds(delayRecoverTime);
        if (playback.IsCurrent)
        {
            _recoveryTimer = null;
            StopVfx();
            playback.Recover();
        }
    }

    protected abstract void StopVfx();
    protected abstract void PlayVfx();
    public abstract bool IsVfxPlaying();

    protected virtual void Update()
    {
        if (isForceRecoverByTime || !isDetecting)
            return;
        // Q2: preserve the existing zero-delay trigger.
        if ((isUsedInThisFrame && isReusableWhenPlaying) || !IsVfxPlaying())
            RecoverSelf();
    }

    private void OnDisable()
    {
        if (isDetecting && _disableRecovery == null)
        {
            _disableRunner = CoroutineManager.Instance;
            _disableRecovery = _disableRunner.StartCoroutine(RecoverSelfNextFrame(CapturePlayback()));
        }
    }

    private IEnumerator RecoverSelfNextFrame(Playback playback)
    {
        yield return null;
        if (playback.IsCurrent)
        {
            _disableRecovery = null;
            _disableRunner = null;
            playback.Recover();
        }
    }

    private void CancelRecoveryJobs()
    {
        if (_recoveryTimer != null)
            StopCoroutine(_recoveryTimer);
        if (_disableRecovery != null && _disableRunner != null)
            _disableRunner.StopCoroutine(_disableRecovery);
        _recoveryTimer = null;
        _disableRecovery = null;
        _disableRunner = null;
    }

    protected virtual void OnDestroy()
    {
        _playGeneration++;
        isDetecting = false;
        CancelRecoveryJobs();
        OnVfxStart = null;
        OnVfxLeave = null;
    }

    public float GetDelayRecoverTime() => delayRecoverTime;

    public override void OnRecovery()
    {
        if (_isRecovering)
            return;
        _isRecovering = true;
        bool notifyLeave = isDetecting;
        isDetecting = false;
        _playGeneration++;
        CancelRecoveryJobs();
        try
        {
            StopVfx();
            if (notifyLeave)
                OnVfxLeave?.Invoke();
        }
        finally
        {
            base.OnRecovery();
            _isRecovering = false;
        }
    }

    public override void OnReUse()
    {
        isUsedInThisFrame = false;
        base.OnReUse();
    }
}
