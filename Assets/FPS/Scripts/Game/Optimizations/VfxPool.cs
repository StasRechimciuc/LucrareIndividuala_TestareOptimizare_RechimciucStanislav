using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Unity.FPS.Game
{
    /// <summary>
    /// Experimentul 1 (03_Performance/experimente/exp1.md): pool generic pentru VFX efemere
    /// (muzzle flash, impact), ca sa elimine Instantiate/Destroy repetat la fiecare tragere/impact.
    /// Inlocuieste doar pattern-ul Instantiate(prefab) + Destroy(instance, delay) folosit in
    /// WeaponController.HandleShoot() si ProjectileStandard.OnHit() pentru efecte vizuale.
    /// </summary>
    public class VfxPool : MonoBehaviour
    {
        static VfxPool s_Instance;

        static VfxPool Instance
        {
            get
            {
                if (s_Instance == null)
                {
                    var go = new GameObject("~VfxPool");
                    s_Instance = go.AddComponent<VfxPool>();
                    DontDestroyOnLoad(go);
                }

                return s_Instance;
            }
        }

        readonly Dictionary<GameObject, Queue<GameObject>> m_Pools = new Dictionary<GameObject, Queue<GameObject>>();
        readonly Dictionary<GameObject, GameObject> m_InstanceToPrefab = new Dictionary<GameObject, GameObject>();

        public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            return Instance.SpawnInternal(prefab, position, rotation, parent);
        }

        public static void Despawn(GameObject instance, float delay)
        {
            Instance.StartCoroutine(Instance.DespawnAfterDelay(instance, delay));
        }

        GameObject SpawnInternal(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
        {
            GameObject instance = null;
            if (m_Pools.TryGetValue(prefab, out Queue<GameObject> pool))
            {
                // Sare peste eventuale instante "fake null" (distruse intre timp din alt motiv,
                // ex. ierarhia parinte a fost distrusa) in loc sa pice cu NullReferenceException.
                while (pool.Count > 0 && instance == null)
                {
                    instance = pool.Dequeue();
                }
            }

            if (instance != null)
            {
                instance.transform.SetParent(parent, false);
                instance.transform.SetPositionAndRotation(position, rotation);
                instance.SetActive(true);

                // Awake (deci si "Play On Awake") nu mai ruleaza la reactivare; repornim explicit
                // orice ParticleSystem, altfel VFX-ul reutilizat ar aparea gol.
                var particleSystems = instance.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < particleSystems.Length; i++)
                {
                    particleSystems[i].Clear(true);
                    particleSystems[i].Play(true);
                }
            }
            else
            {
                instance = Instantiate(prefab, position, rotation, parent);
                m_InstanceToPrefab[instance] = prefab;
            }

            return instance;
        }

        IEnumerator DespawnAfterDelay(GameObject instance, float delay)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            if (instance == null)
                yield break;

            instance.SetActive(false);

            if (m_InstanceToPrefab.TryGetValue(instance, out GameObject prefab))
            {
                if (!m_Pools.TryGetValue(prefab, out Queue<GameObject> pool))
                {
                    pool = new Queue<GameObject>();
                    m_Pools[prefab] = pool;
                }

                pool.Enqueue(instance);
            }
        }
    }
}
