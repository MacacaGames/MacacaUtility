using UnityEngine;

public class PoolableObject : TransformCacheBase
{
    [System.NonSerialized] private nObjectPool _leasePool;
    internal nObjectPool Owner => _leasePool;
    internal bool HasOwner => !ReferenceEquals(_leasePool, null);

    internal void BindPool(nObjectPool pool)
    {
        _leasePool = pool;
        poolKey = pool.poolKey;
    }

    private bool _leaseActive;
    public ulong LeaseGeneration { get; private set; }

    internal void BeginLease(nObjectPool pool)
    {
        BindPool(pool);
        _leaseActive = true;
        LeaseGeneration++;
    }

    internal void EndLease()
    {
        _leaseActive = false;
        LeaseGeneration++;
    }

    public bool IsCurrentLease(ulong generation)
        => this != null && _leaseActive && LeaseGeneration == generation &&
           _leasePool != null && !_leasePool.IsDisposed;

    public void RecoverLease(ulong generation)
    {
        if (IsCurrentLease(generation))
            RecoverSelf();
    }

    /// <summary>Runtime pool key. Not a Unity instance ID and not persistent across sessions.</summary>
    public int poolKey { get; private set; }

    public void SetPoolKey(int key)
    {
        // A legacy key can associate an unbound object, but cannot transfer a live lease.
        poolKey = key;
    }

    private nObjectPool RecoveryTarget()
    {
        if (this == null)
            return null;
        // Never treat a disposed/destroyed owner as an unbound scene object.
        if (HasOwner)
            return _leaseActive && _leasePool != null && !_leasePool.IsDisposed ? _leasePool : null;
        return ObjectPoolManager.GetObjectPool(this);
    }

    public virtual void RecoverSelf()
    {
        var pool = RecoveryTarget();
        if (pool != null)
            pool.Recovery(this);
    }

    public virtual void RecoverSelf(float delay)
    {
        var pool = RecoveryTarget();
        if (pool != null)
            pool.Recovery(this, delay);
    }

    /// <summary>
    /// 如果希望 onRecovery 的時候關閉 gameObject，請記得呼叫 base.OnRecovery(),並且 OnReUse 記得呼叫 base.OnReuse() 來 active GameObject
    /// </summary>
    public virtual void OnRecovery()
    {
        gameObject.SetActive(false);
    }
    public virtual void OnReUse()
    {
        gameObject.SetActive(true);
    }
}
