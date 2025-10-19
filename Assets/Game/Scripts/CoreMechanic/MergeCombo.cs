using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameComponentArchitecture
{
    public static class MergeCombo
    {
        public const float INITIAL_SLOW = 0.2f;
        private const float ACCEL = 0.70f;
        private const int RESET_IDLE_MS = 700;

        private static int _step;
        private static uint _version;

        public static int Bump()
        {
            _step = Mathf.Max(0, _step) + 1;
            uint v = ++_version;
            DebounceResetAsync(v).Forget();
            return _step;
        }

        public static float DurationMultiplier()
        {
            if (_step <= 1) return INITIAL_SLOW;
            return INITIAL_SLOW * Mathf.Pow(ACCEL, _step - 1);
        }

        private static async UniTaskVoid DebounceResetAsync(uint guard)
        {
            await UniTask.Delay(RESET_IDLE_MS);
            if (guard != _version) return;
            _step = 0;
        }
    }
}
