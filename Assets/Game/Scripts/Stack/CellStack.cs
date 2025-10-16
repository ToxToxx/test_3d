using System;
using UnityEngine;

namespace Game
{
    [DisallowMultipleComponent]
    public sealed class CellStack : Stack
    {
        [SerializeField] private ColorId[] _needOrder = Array.Empty<ColorId>();
        private int _needIndex;

        public bool HasNeed => _needIndex < _needOrder.Length;
        public bool NeedComplete => _needIndex >= _needOrder.Length;
        public ColorId NextNeed => HasNeed ? _needOrder[_needIndex] : ColorId.None;

        public override void Rebuild()
        {
            base.Rebuild();
            _needIndex = 0;
        }

        public bool TryAcceptOneFrom(Stack donor)
        {
            if (donor == null) return false;
            if (!HasNeed) return false;
            if (!donor.TryPeekTop(out var color)) return false;
            if (color != NextNeed) return false;

            donor.TryPopTop(out _);
            PushTop(color);
            _needIndex++;
            return true;
        }
    }
}
