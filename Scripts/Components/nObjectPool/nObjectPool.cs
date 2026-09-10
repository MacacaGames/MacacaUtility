using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System;
using System.Linq;

public class nObjectPool : MonoBehaviour
{
    private GameObject poolRoot;
    public bool IsDisposed { get; private set; }
    private bool _initialized;
    private readonly Dictionary<PoolableObject, List<Coroutine>> _delayedRecoveries =
        new Dictionary<PoolableObject, List<Coroutine>>();
    // Includes objects queued for deferred Destroy (overflow and low-memory eviction).
    private readonly List<PoolableObject> _instances = new List<PoolableObject>();

    [SerializeField]
    private PoolableObject poolableObject;

    public int poolKey { get; private set; }

    [SerializeField]
    private int initailSize = 3;
    [SerializeField]
    private int maxSize = 20;
    [SerializeField]
    private Queue<PoolableObject> m_pool = new Queue<PoolableObject>();
    [SerializeField]
    private HashSet<PoolableObject> m_pool_using = new HashSet<PoolableObject>();

    [SerializeField] bool autoInit = false;
    [SerializeField] bool stayTransform = true;
    void Awake()
    {
        if (autoInit)
        {
            Init(poolableObject, initailSize);
        }
    }

    public void Init()
    {
        Init(poolableObject, initailSize);
    }

    public void Init(PoolableObject obj, int size, int max = 20)
    {
        if (_initialized || IsDisposed)
            return;
        _initialized = true;
        poolableObject = obj;
        initailSize = size;
        maxSize = max;

        poolKey = poolableObject.GetInstanceID();
        poolRoot = new GameObject("Pool_" + obj.name + "_" + poolKey);
        poolRoot.transform.SetParent(transform, stayTransform);
        poolRoot.SetActive(false);
        for (int cnt = 0; cnt < initailSize; cnt++)
        {
            PoolableObject newOne = NewOne();
            newOne.BeginLease(this);
            m_pool_using.Add(newOne);
            Recovery(newOne);
        }
    }
    public T ReUse<T>(Vector3 position, Quaternion rotation, Transform parent = null)
    {
        PoolableObject poolableObject = ReUse(position, rotation, parent);
        return poolableObject != null ? poolableObject.GetComponent<T>() : default;
    }

    public PoolableObject ReUse(Vector3 position, Quaternion rotation, Transform parent = null, Vector3? localScale = null)
    {
        if (IsDisposed || poolRoot == null)
            return null;
        PoolableObject poolableObject = null;
        while (m_pool.Count > 0 && poolableObject == null)
            poolableObject = m_pool.Dequeue();

        if (poolableObject == null)
            poolableObject = NewOne();

        GameObject poolableObj = poolableObject.gameObject;
        Transform poolableTransform = poolableObj.transform;
        poolableTransform.SetParent(parent);
        poolableTransform.SetPositionAndRotation(position, rotation);
        if (localScale.HasValue)
            poolableTransform.localScale = localScale.Value;
        poolableObject.BeginLease(this);
        m_pool_using.Add(poolableObject);
        var generation = poolableObject.LeaseGeneration;
        poolableObject.OnReUse();
        return poolableObject.IsCurrentLease(generation) ? poolableObject : null;
    }

    PoolableObject NewOne()
    {
        // Instantiate below an inactive root so OnEnable/PlayOnAwake cannot run
        // before the borrower applies its transform and scale.
        PoolableObject newOne = Instantiate(poolableObject, poolRoot.transform);
        newOne.gameObject.SetActive(false);
        _instances.RemoveAll(instance => instance == null);
        _instances.Add(newOne);
        newOne.SetPoolKey(poolKey);
        return newOne;
    }

    public void Recovery(PoolableObject poolableObject)
    {
        if (IsDisposed || poolableObject == null || poolRoot == null || m_pool.Contains(poolableObject))
            return;

        // Legacy scene-authored objects may join a pool on their first return.
        if (!m_pool_using.Remove(poolableObject))
        {
            if (poolableObject.poolKey != 0)
                return;
            poolableObject.SetPoolKey(poolKey);
            _instances.Add(poolableObject);
        }
        CancelDelayedRecovery(poolableObject);
        poolableObject.EndLease(); // Invalidate before any user callback or OnDisable.
        try { poolableObject.OnRecovery(); }
        catch (Exception exception) { Debug.LogException(exception); }
        if (IsDisposed || poolableObject == null || poolRoot == null)
            return;
        poolableObject.gameObject.SetActive(false);
        poolableObject.transform.SetParent(poolRoot.transform);
        if (m_pool.Count >= maxSize)
        {
            Destroy(poolableObject.gameObject);
            return;
        }
        m_pool.Enqueue(poolableObject);
    }

    public void Recovery(PoolableObject poolableObject, float sec)
    {
        if (IsDisposed || poolableObject == null || poolRoot == null)
            return;
        // A scene-authored object has not been borrowed yet; adopt it before scheduling.
        if (poolableObject.poolKey == 0)
        {
            poolableObject.SetPoolKey(poolKey);
            poolableObject.BeginLease(this);
            m_pool_using.Add(poolableObject);
            _instances.Add(poolableObject);
        }
        if (!_delayedRecoveries.TryGetValue(poolableObject, out var jobs))
            _delayedRecoveries[poolableObject] = jobs = new List<Coroutine>();
        var playback = (poolableObject as PoolableVfx)?.CapturePlayback() ?? default;
        jobs.Add(StartCoroutine(DelayRecovery(poolableObject, sec, poolableObject.LeaseGeneration, playback, playback.IsCurrent)));
    }

    internal void CancelDelayedRecovery(PoolableObject instance)
    {
        if (!_delayedRecoveries.TryGetValue(instance, out var jobs))
            return;
        _delayedRecoveries.Remove(instance);
        foreach (var job in jobs)
            StopCoroutine(job);
    }

    IEnumerator DelayRecovery(PoolableObject poolableObject, float time, ulong generation, PoolableVfx.Playback playback, bool checkPlayback)
    {
        yield return Yielders.GetWaitForSeconds(time);
        if (!IsDisposed && poolableObject != null && poolableObject.IsCurrentLease(generation) &&
            (!checkPlayback || playback.IsCurrent))
            Recovery(poolableObject);
    }

    public bool isReachPoolMax()
    {
        return m_pool.Count <= 0 ? true : false;
    }

    public void RecoveryAll()
    {
        foreach (PoolableObject poolableObject in m_pool_using.ToArray())
        {
            if (poolableObject != null)
            {
                poolableObject.RecoverSelf();
                //m_pool.Enqueue(poolableObject);
                //GameObject poolableObj = poolableObject.gameObject;
                //poolableObj.SetActive(false);
                //poolableObj.transform.SetParent(poolRoot.transform);
            }
            else
            {
                Debug.LogWarningFormat("{0} 池內物件發生未回收就被刪除的情況", poolRoot.name);
            }
        }
        m_pool_using.RemoveWhere(instance => instance == null);
    }

    /// <summary>
    /// Destroys only inactive instances. Active instances may still have pending gameplay
    /// callbacks and will return to this pool normally when they finish.
    /// </summary>
    public int DestroyIdleObjects()
    {
        int destroyedCount = 0;
        while (m_pool.Count > 0)
        {
            var pooledObject = m_pool.Dequeue();
            if (pooledObject == null)
                continue;

            Destroy(pooledObject.gameObject);
            destroyedCount++;
        }

        return destroyedCount;
    }

    /// <summary>
    /// 銷毀池中所有物件（閒置 + 使用中），並銷毀 poolRoot。
    /// </summary>
    public IReadOnlyList<UnityEngine.Object> DestroyAll()
    {
        var pending = new List<UnityEngine.Object>();
        if (IsDisposed)
            return pending;
        IsDisposed = true;
        StopAllCoroutines(); // This component owns only pool recovery jobs.
        _delayedRecoveries.Clear();
        foreach (var instance in _instances.ToArray())
        {
            if (instance == null)
                continue;
            pending.Add(instance.gameObject);
            instance.EndLease();
            if (m_pool_using.Contains(instance))
            {
                try { instance.OnRecovery(); }
                catch (Exception exception) { Debug.LogException(exception); }
            }
            Destroy(instance.gameObject);
        }
        _instances.Clear();
        m_pool_using.Clear();
        m_pool.Clear();
        poolableObject = null;
        if (poolRoot != null)
        {
            pending.Add(poolRoot);
            Destroy(poolRoot);
            poolRoot = null;
        }
        pending.Add(this);
        Destroy(this);
        return pending;
    }

    public int Count()
    {
        return m_pool.Count;
    }
}
