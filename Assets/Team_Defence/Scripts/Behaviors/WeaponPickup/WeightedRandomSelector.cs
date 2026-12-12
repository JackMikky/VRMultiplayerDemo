using System;
using System.Collections.Generic;
using UnityEngine;

public static class WeightedRandomSelector
{
    public static T Select<T>(
        IReadOnlyList<T> items,
        Func<T, float> weightSelector,
        Func<float, float> rollSelector = null,
        Func<int, int> fallbackIndexSelector = null)
    {
        if (items == null || items.Count == 0)
        {
            return default;
        }

        List<T> positiveItems = new List<T>();
        List<float> positiveWeights = new List<float>();
        float totalWeight = 0f;

        if (weightSelector != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                float weight = Mathf.Max(0f, weightSelector(items[i]));
                if (weight > 0f)
                {
                    positiveItems.Add(items[i]);
                    positiveWeights.Add(weight);
                    totalWeight += weight;
                }
            }
        }

        if (totalWeight <= 0f)
        {
            int fallbackIndex = fallbackIndexSelector != null
                ? Mathf.Clamp(fallbackIndexSelector(items.Count), 0, items.Count - 1)
                : UnityEngine.Random.Range(0, items.Count);
            return items[fallbackIndex];
        }

        float rawRoll = rollSelector != null ? rollSelector(totalWeight) : UnityEngine.Random.Range(0f, totalWeight);
        float roll = Mathf.Clamp(rawRoll, 0f, totalWeight);
        float cumulative = 0f;

        for (int i = 0; i < positiveItems.Count; i++)
        {
            cumulative += positiveWeights[i];
            if (roll < cumulative || i == positiveItems.Count - 1)
            {
                return positiveItems[i];
            }
        }

        return positiveItems[positiveItems.Count - 1];
    }
}

