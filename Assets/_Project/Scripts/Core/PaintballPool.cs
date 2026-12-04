using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

public class PaintballPool : MonoBehaviour
{
    [SerializeField, Required] private Paintball prefab;
    [SerializeField] private int prewarmCount = 30;
    [SerializeField] private int maxSize = 60;

    private ObjectPool<Paintball> pool;

    public bool IsReady => pool != null;

    private void Awake()
    {
        if (prefab == null)
        {
            Debug.LogError($"{name}: PaintballPool requires a Paintball prefab reference.", this);
            enabled = false;
            return;
        }

        pool = new ObjectPool<Paintball>(
            createFunc: Create,
            actionOnGet: ball => ball.gameObject.SetActive(true),
            actionOnRelease: ball => ball.gameObject.SetActive(false),
            actionOnDestroy: ball => Destroy(ball.gameObject),
            collectionCheck: true,
            defaultCapacity: prewarmCount,
            maxSize: maxSize);

        Prewarm();
    }


//Prewarming creates all 30 balls while the level loads, so the first burst of fire doesn't stutter
    private void Prewarm()
    {
        if (pool == null)
            return;

        var temp = new List<Paintball>(prewarmCount);
        for (int i = 0; i < prewarmCount; i++)
        {
            Paintball ball = pool.Get();
            if (ball != null)
                temp.Add(ball);
        }
        foreach (Paintball ball in temp)
        {
            if (ball != null)
                pool.Release(ball);
        }
    }

    private Paintball Create()
    {
        if (prefab == null)
        {
            Debug.LogError($"{name}: Cannot create paintball - prefab is null.", this);
            return null;
        }
        Paintball ball = Instantiate(prefab, transform);
        ball.gameObject.SetActive(false);
        return ball;
    }

    public Paintball Get()
    {
        if (pool == null)
        {
            Debug.LogError($"{name}: PaintballPool is not initialized.", this);
            return null;
        }
        return pool.Get();
    }

    public void Release(Paintball ball)
    {
        if (pool != null && ball != null)
            pool.Release(ball);
    }
}