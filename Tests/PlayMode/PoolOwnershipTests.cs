using System.Collections;
using MacacaGames;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MacacaGames.Tests
{
    public class PoolOwnershipTests
    {
        GameObject root;
        PoolableObject source;

        PoolableObject Make(string name = "Source")
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(root.transform, false);
            return obj.AddComponent<PoolableObject>();
        }

        static PoolableObject Rent(nObjectPool pool) => pool.ReUse(Vector3.zero, Quaternion.identity);

        [SetUp]
        public void Before()
        {
            root = new GameObject("Pool fixture");
            source = Make();
        }

        [UnityTearDown]
        public IEnumerator After()
        {
            ObjectPoolManager.DestroyAllPools();
            Object.Destroy(root);
            yield return null;
        }

        [Test]
        public void SameSourceReusesOnePoolAndSameNamedSourcesStaySeparate()
        {
            var a = ObjectPoolManager.GetObjectPool(source, 1);
            var b = ObjectPoolManager.GetObjectPool(Make(), 0);
            Assert.AreSame(a, ObjectPoolManager.GetObjectPool(source));
            Assert.AreNotSame(a, b);
            Assert.AreNotEqual(0, a.poolKey);
            Assert.AreNotEqual(a.poolKey, b.poolKey);
            Assert.AreEqual(1, a.Count());
            Assert.AreEqual(0, b.Count());
        }

        [Test]
        public void LegacyIntApiAndNamedParameters()
        {
            var pool = ObjectPoolManager.GetObjectPool(poolableObject: source, defaultSize: 0);
            int key = pool.poolKey;
            var legacy = Make();
            legacy.SetPoolKey(key: key);
            int preserved = legacy.poolKey;
            Assert.AreEqual(key, preserved);
            Assert.AreSame(pool, ObjectPoolManager.GetObjectPool(legacy));
            legacy.RecoverSelf();
            Assert.AreSame(legacy, Rent(pool));
        }

        [Test]
        public void ManualPoolReturnsWithoutManagerLookup()
        {
            var manual = root.AddComponent<nObjectPool>();
            manual.Init(source, 0);
            var item = Rent(manual);
            Assert.AreSame(manual, ObjectPoolManager.GetObjectPool(item));
            item.RecoverSelf();
            Assert.AreEqual(1, manual.Count());
            Assert.AreSame(item, Rent(manual));
            manual.DestroyAll();
        }

        [Test]
        public void OwnerWinsAgainstWrongKeyAndWrongPool()
        {
            var a = ObjectPoolManager.GetObjectPool(source, 0);
            var b = ObjectPoolManager.GetObjectPool(Make(), 0);
            var item = Rent(a);
            item.SetPoolKey(b.poolKey);
            b.Recovery(item);
            b.Recovery(item, 0);
            Assert.IsTrue(item.gameObject.activeSelf);
            item.RecoverSelf();
            item.RecoverSelf();
            Assert.AreEqual(0, b.Count());
            Assert.AreEqual(1, a.Count());
            Assert.AreSame(item, Rent(a));
            Assert.AreEqual(a.poolKey, item.poolKey);
        }

        [Test]
        public void SceneObjectCanRecoverBeforeFirstBorrow()
        {
            source.RecoverSelf();
            var pool = ObjectPoolManager.GetObjectPool(source);
            Assert.AreEqual(pool.poolKey, source.poolKey);
            Assert.IsFalse(source.gameObject.activeSelf);
            Assert.AreEqual(4, pool.Count());
        }

        [UnityTest]
        public IEnumerator SceneObjectCanScheduleFirstReturn()
        {
            source.RecoverSelf(0.01f);
            var pool = ObjectPoolManager.GetObjectPool(source);
            yield return new WaitForSeconds(0.08f);
            Assert.AreEqual(4, pool.Count());
            Assert.IsFalse(source.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator OldTimersCannotRecoverNewBorrower()
        {
            var pool = ObjectPoolManager.GetObjectPool(source, 0);
            var first = Rent(pool);
            first.RecoverSelf(0.01f);
            first.RecoverSelf(0.02f);
            first.RecoverSelf();
            var next = Rent(pool);
            Assert.AreSame(first, next);
            yield return new WaitForSeconds(0.08f);
            Assert.IsTrue(next.gameObject.activeSelf);
            Assert.AreEqual(0, pool.Count());
            next.RecoverSelf(0.01f);
            yield return new WaitForSeconds(0.08f);
            Assert.AreEqual(1, pool.Count());
        }

        [UnityTest]
        public IEnumerator TeardownDoesNotRevivePoolOrRecycleKeys()
        {
            var pool = ObjectPoolManager.GetObjectPool(source, 0);
            var stale = Make();
            stale.SetPoolKey(pool.poolKey);
            var borrowed = Rent(pool);
            borrowed.RecoverSelf(0.01f);
            ObjectPoolManager.DestroyAllPools();
            borrowed.RecoverSelf();
            Assert.IsNull(ObjectPoolManager.GetObjectPool(borrowed));
            var fresh = ObjectPoolManager.GetObjectPool(source, 0);
            Assert.AreNotEqual(stale.poolKey, fresh.poolKey);
            stale.RecoverSelf();
            Assert.IsNull(ObjectPoolManager.GetObjectPool(stale));
            yield return new WaitForSeconds(0.08f);
            Assert.IsTrue(borrowed == null);
            Assert.AreSame(fresh, ObjectPoolManager.GetObjectPool(source));
            Assert.AreEqual(0, fresh.Count());
        }

        [UnityTest]
        public IEnumerator DestroyOneKeepsTheOtherSourceAndItsReplacement()
        {
            var old = ObjectPoolManager.GetObjectPool(source, 0);
            var otherSource = Make();
            var other = ObjectPoolManager.GetObjectPool(otherSource, 0);
            old.DestroyAll();
            var next = ObjectPoolManager.GetObjectPool(source, 0);
            Assert.AreNotSame(old, next);
            yield return null;
            Assert.AreSame(next, ObjectPoolManager.GetObjectPool(source));
            Assert.AreSame(other, ObjectPoolManager.GetObjectPool(otherSource));
        }

        [Test]
        public void TypedOverloadsAndBulkRecovery()
        {
            var pool = ObjectPoolManager.GetObjectPool(source, 0);
            var a = ObjectPoolManager.GetObject<PoolableObject>(source, root.transform);
            var b = ObjectPoolManager.GetObject<PoolableObject>(source, Vector3.up, Quaternion.identity);
            var c = ObjectPoolManager.GetObject(source, Vector3.right, Quaternion.identity);
            Assert.AreSame(root.transform, a.transform.parent);
            Assert.AreEqual(Vector3.up, b.transform.position);
            Assert.AreEqual(Vector3.right, c.transform.position);
            ObjectPoolManager.RecoveryAllPools();
            Assert.AreEqual(3, pool.Count());
        }

        [UnityTest]
        public IEnumerator DestroyedTemplateDoesNotInstantiateMissingObject()
        {
            var pool = ObjectPoolManager.GetObjectPool(source, 0);
            Object.Destroy(source.gameObject);
            yield return null;
            Assert.IsNull(Rent(pool));
            Assert.IsNull(ObjectPoolManager.GetObjectPool(source));
        }

        [UnityTest]
        public IEnumerator DisabledEffectCannotReturnTheNextBorrower()
        {
            var effect = source.gameObject.AddComponent<PoolTestEffect>();
            var pool = ObjectPoolManager.GetObjectPool(effect, 1);
            var first = (PoolTestEffect)Rent(pool);
            Assert.IsTrue(first.isActiveAndEnabled);
            first.Play();
            first.enabled = false;
            first.RecoverSelf();
            var next = (PoolTestEffect)Rent(pool);
            Assert.AreSame(first, next);
            next.enabled = true;
            next.Play();
            yield return null;
            yield return null;
            Assert.IsTrue(next.isActiveAndEnabled);
            Assert.IsTrue(next.IsVfxPlaying());
            Assert.AreEqual(0, pool.Count());
            next.RecoverSelf();
            Assert.AreEqual(1, pool.Count());
        }

        [Test]
        public void MaxSizeAndDuplicateReturn()
        {
            var pool = root.AddComponent<nObjectPool>();
            pool.Init(source, 0, max: 1);
            var a = Rent(pool);
            var b = Rent(pool);
            a.RecoverSelf();
            a.RecoverSelf();
            b.RecoverSelf();
            Assert.AreEqual(1, pool.Count());
            Assert.AreSame(a, Rent(pool));
            pool.DestroyAll();
        }

        [UnityTest]
        public IEnumerator PaletteHandlesMissingAndChangedReferences()
        {
            var ui = new GameObject("UI", typeof(RectTransform), typeof(Image), typeof(Button));
            ui.transform.SetParent(root.transform, false);
            var control = ui.AddComponent<PaletteControl>();
            control.shadowImage = ui.GetComponent<Image>();
            var first = ScriptableObject.CreateInstance<SelectablePalette>();
            var second = ScriptableObject.CreateInstance<SelectablePalette>();
            try
            {
                first.shadowNormalColor = Color.red;
                second.shadowNormalColor = Color.green;
                second.shadowDisabledColor = Color.blue;
                control.SetPalette(null);
                yield return null;
                control.SetPalette(first);
                Assert.AreEqual(Color.red, control.shadowImage.color);
                control.SetPalette(second);
                Assert.AreEqual(Color.green, control.shadowImage.color);
                ui.GetComponent<Button>().interactable = false;
                yield return null;
                Assert.AreEqual(Color.blue, control.shadowImage.color);
                control.SetPalette(null);
                yield return null;
                Assert.AreEqual(Color.blue, control.shadowImage.color);
            }
            finally
            {
                Object.Destroy(first);
                Object.Destroy(second);
            }
        }

#if UNITY_EDITOR
        [Test]
        public void PrefabAssetAndItsClonesShareOnePool()
        {
            var path = UnityEditor.AssetDatabase.GenerateUniqueAssetPath("Assets/PoolTest.prefab");
            try
            {
                var prefab = UnityEditor.PrefabUtility.SaveAsPrefabAsset(source.gameObject, path)
                    .GetComponent<PoolableObject>();
                var pool = ObjectPoolManager.GetObjectPool(prefab, 1);
                pool.Recovery(prefab);
                pool.Recovery(prefab, 0);
                Assert.AreEqual(0, prefab.poolKey);
                Assert.AreEqual(1, pool.Count());
                var item = Rent(pool);
                Assert.AreNotSame(prefab, item);
                Assert.AreSame(pool, ObjectPoolManager.GetObjectPool(prefab));
                Assert.AreSame(pool, ObjectPoolManager.GetObjectPool(item));
                item.RecoverSelf();
                Assert.AreEqual(1, pool.Count());
                pool.DestroyAll();
            }
            finally { UnityEditor.AssetDatabase.DeleteAsset(path); }
        }
#endif
    }
}
