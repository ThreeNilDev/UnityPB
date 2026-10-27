using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

public class PaintballPool : MonoBehaviour
{
    [SerializeField] private Paintball prefab;
    [SerializeField] private int prewarmCount = 30;
    [SerializeField] private int maxSize = 60;

    private ObjectPool<Paintball> pool;

    private void Awake()
    {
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
        var temp = new List<Paintball>(prewarmCount);
        for (int i = 0; i < prewarmCount; i++) temp.Add(pool.Get());
        foreach (Paintball ball in temp) pool.Release(ball);
    }

    private Paintball Create()
    {
        Paintball ball = Instantiate(prefab, transform);
        ball.gameObject.SetActive(false);
        return ball;
    }

    public Paintball Get() => pool.Get();
    public void Release(Paintball ball) => pool.Release(ball);
}