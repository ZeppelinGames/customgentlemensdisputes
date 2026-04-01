using System;
using UnityEngine;

namespace customgentlemensdisputes.maps {
    public abstract class CustomMap {
        /// <summary>Must exactly match the scene name in the AssetBundle.</summary>
        public abstract string SceneName { get; }

        /// <summary>Display name shown in map selection UI.</summary>
        public abstract string DisplayName { get; }

        /// <summary>Item spawn rate multiplier. 1f = normal.</summary>
        public abstract float MaxItemSpawnMultiplier { get; }

        public virtual string IconAssetPath => null;
    }
}
