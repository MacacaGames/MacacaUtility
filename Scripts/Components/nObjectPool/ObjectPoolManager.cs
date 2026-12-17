using System.Collections.Generic;
using UnityEngine;

public class ObjectPoolManager : UnitySingleton<ObjectPoolManager>
{
    private static bool _isDestroyingPools;
    // Source identity never crosses the public API. Zero means "not assigned".
    private static readonly Dictionary<PoolableObject, nObjectPool> PoolsBySource =
        new Dictionary<PoolableObject, nObjectPool>();
    private static readonly Dictionary<int, nObjectPool> PoolDict = new Dictionary<int, nObjectPool>();
    private static int _nextPoolKey;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry()
    {
        PoolDict.Clear();
        PoolsBySource.Clear();
        _isDestroyingPools = false;
        // Keep the high-water mark when domain reload is disabled. Never recycle a stale key.
    }

    internal static int AllocatePoolKey() => checked(++_nextPoolKey);

    internal static void Register(PoolableObject source, nObjectPool pool)
    {
        PoolsBySource[source] = pool;
        PoolDict.Add(pool.poolKey, pool);
    }

    internal static void Unregister(PoolableObject source, nObjectPool pool)
    {
        // Unity's destroyed objects compare equal to null but can still be dictionary keys.
        if (!ReferenceEquals(source, null) && PoolsBySource.TryGetValue(source, out var current)
            && ReferenceEquals(current, pool))
            PoolsBySource.Remove(source);
        if (PoolDict.TryGetValue(pool.poolKey, out current) && ReferenceEquals(current, pool))
            PoolDict.Remove(pool.poolKey);
    }

    public static nObjectPool GetObjectPool(PoolableObject poolableObject, int defaultSize = DEFAULT_POOL_SIZE)
    {
        if (poolableObject == null || _isDestroyingPools)
            return null;
        if (TryGetExistingObjectPool(poolableObject, out var pool))
            return pool;
        if (poolableObject.HasOwner || poolableObject.poolKey != 0)
            return null;
        return CreateNewObjectPool(poolableObject, defaultSize);
    }

    /// <summary>Look up an owner, legacy key or source without creating a pool.</summary>
    public static bool TryGetExistingObjectPool(PoolableObject poolableObject, out nObjectPool pool)
    {
        pool = null;
        if (poolableObject == null || _isDestroyingPools)
            return false;
        if (poolableObject.HasOwner)
            pool = poolableObject.Owner;
        else if (poolableObject.poolKey != 0)
            PoolDict.TryGetValue(poolableObject.poolKey, out pool);
        else
            PoolsBySource.TryGetValue(poolableObject, out pool);

        if (pool != null && !pool.IsDisposed)
            return true;
        pool = null;
        return false;
    }

    public static PoolableObject GetObject(PoolableObject poolableObject, Vector3 pos, Quaternion rot, Transform parent = null)
    {
        var pool = GetObjectPool(poolableObject);
        return pool != null ? pool.ReUse(pos, rot, parent) : null;
    }
    public static T GetObject<T>(PoolableObject poolableObject, Vector3 pos, Quaternion rot, Transform parent = null) where T : Component
    {
        var pool = GetObjectPool(poolableObject);
        return pool != null ? pool.ReUse<T>(pos, rot, parent) : null;
    }

    public static T GetObject<T>(PoolableObject poolableObject, Transform parent = null) where T : Component
    {
        if (poolableObject == null || _isDestroyingPools)
            return null;

        var transformCache = poolableObject.transformCache;
        var pool = GetObjectPool(poolableObject);
        return pool != null ? pool.ReUse<T>(transformCache.position, transformCache.rotation, parent) : null;
    }

    public static void RecoveryAllPools()
    {
        foreach (var pool in new List<nObjectPool>(PoolDict.Values))
        {
            if (pool != null)
                pool.RecoveryAll();
        }
        Debug.Log("[PoolManager] RecoveryAllPools completed.");
    }

    /// <summary>
    /// Destroys only currently idle instances. Active instances and their prefab owners
    /// remain valid, so this is safe to use while gameplay is still running.
    /// </summary>
    public static int DestroyIdleObjectsInAllPools()
    {
        int destroyedCount = 0;
        foreach (var pool in new List<nObjectPool>(PoolDict.Values))
        {
            if (pool != null)
                destroyedCount += pool.DestroyIdleObjects();
        }

        Debug.Log($"[PoolManager] DestroyIdleObjectsInAllPools completed: destroyed={destroyedCount}.");
        return destroyedCount;
    }

    /// <summary>
    /// 銷毀所有池中的閒置物件並清空池字典，真正釋放記憶體。
    /// 應在戰鬥結束等重大場景轉換時呼叫。
    /// </summary>
    public static IReadOnlyList<UnityEngine.Object> DestroyAllPools()
    {
        var pending = new List<UnityEngine.Object>();
        if (_isDestroyingPools)
            return pending;
        _isDestroyingPools = true;
        var pools = new List<nObjectPool>(PoolDict.Values);
        PoolDict.Clear(); // Detach both indexes before callbacks can attempt recovery.
        PoolsBySource.Clear();
        try
        {
            foreach (var pool in pools)
                if (pool != null)
                    pending.AddRange(pool.DestroyAll());
        }
        finally
        {
            _isDestroyingPools = false;
        }
        return pending;
    }

    const int DEFAULT_POOL_SIZE = 3;
    static nObjectPool CreateNewObjectPool(PoolableObject refIPoolable, int size = DEFAULT_POOL_SIZE)
    {
        nObjectPool pool = Instance.gameObject.AddComponent<nObjectPool>();
        try
        {
            pool.InitManaged(refIPoolable, size);
        }
        catch
        {
            pool.DestroyAll();
            throw;
        }
        if (pool == null || pool.IsDisposed)
            return null;
        Debug.LogFormat("[PoolManager][CreateNewPool] 創建新池: {0}", pool.poolKey);
        return pool;
    }
}
