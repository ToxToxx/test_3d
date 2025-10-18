using UnityEngine;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class StackLayerSwitcher : MonoBehaviour
    {
        [SerializeField] private int layerWhenInCell = 0;
        [SerializeField] private int layerWhenFree = 0;

        void OnEnable() => Apply();
        void OnTransformParentChanged() => Apply();

        public void Apply()
        {
            var inCell = GetComponentInParent<HexCell>(true) != null;
            gameObject.layer = inCell ? layerWhenInCell : layerWhenFree;
        }

        public void SetLayers(int inCell, int free)
        {
            layerWhenInCell = inCell;
            layerWhenFree = free;
            Apply();
        }
    }
}
