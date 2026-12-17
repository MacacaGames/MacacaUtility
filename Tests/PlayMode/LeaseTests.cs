using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MacacaGames.Tests
{
    public class LeaseTests
    {
        PoolableObject source;

        [SetUp]
        public void Before() => source = new GameObject("Source").AddComponent<PoolableObject>();

        [UnityTearDown]
        public IEnumerator After()
        {
            ObjectPoolManager.DestroyAllPools();
            if (source != null) Object.Destroy(source.gameObject);
            yield return null;
        }

        [Test]
        public void ProbeDoesNotCreateAndDisposedOwnerIsRejected()
        {
            Assert.IsFalse(ObjectPoolManager.TryGetExistingObjectPool(source, out var missing));
            Assert.IsNull(missing);
            var pool = ObjectPoolManager.GetObjectPool(source, 0);
            var item = pool.ReUse(Vector3.zero, Quaternion.identity);
            Assert.IsTrue(ObjectPoolManager.TryGetExistingObjectPool(item, out var owner));
            Assert.AreSame(pool, owner);
            var pending = ObjectPoolManager.DestroyAllPools();
            CollectionAssert.Contains(pending, item.gameObject);
            Assert.IsFalse(ObjectPoolManager.TryGetExistingObjectPool(item, out var gone));
            Assert.IsNull(gone);
            Assert.IsFalse(ObjectPoolManager.TryGetExistingObjectPool(source, out _));
        }

        [Test]
        public void StaleLeaseCannotAffectNextBorrower()
        {
            var pool = ObjectPoolManager.GetObjectPool(source, 1);
            var a = pool.ReUse(Vector3.one, Quaternion.identity);
            ulong previous = a.LeaseGeneration;
            a.RecoverLease(previous);
            var b = pool.ReUse(Vector3.zero, Quaternion.identity, localScale: Vector3.one * 2);
            Assert.AreSame(a, b);
            Assert.AreEqual(Vector3.one * 2, b.transform.localScale);
            a.RecoverLease(previous);
            Assert.IsFalse(b.IsCurrentLease(previous));
            Assert.IsTrue(b.IsCurrentLease(b.LeaseGeneration));
            Assert.AreEqual(0, pool.Count());
        }

        [Test]
        public void EvictIdleKeepsActiveLease()
        {
            var pool = ObjectPoolManager.GetObjectPool(source, 3);
            var active = pool.ReUse(Vector3.zero, Quaternion.identity);
            Assert.AreEqual(2, ObjectPoolManager.DestroyIdleObjectsInAllPools());
            Assert.IsTrue(active.IsCurrentLease(active.LeaseGeneration));
            active.RecoverSelf();
            Assert.AreEqual(1, pool.Count());
        }
    }
}
