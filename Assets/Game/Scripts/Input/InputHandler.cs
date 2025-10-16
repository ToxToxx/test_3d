using System;
using UniRx;
using UnityEngine;

namespace Game
{
    [DisallowMultipleComponent]
    public sealed class InputHandler : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private LayerMask _draggableLayer;
        [SerializeField] private float _rayDistance = 200f;

        private IInputSource _input;
        private Transform _dragTarget;
        private Plane _dragPlane;
        private Vector3 _offset;
        private float _baseY;
        private bool _dragging;

        private readonly Subject<DragStart> _onStart = new Subject<DragStart>();
        private readonly Subject<DragUpdate> _onUpdate = new Subject<DragUpdate>();
        private readonly Subject<DragEnd> _onEnd = new Subject<DragEnd>();

        public IObservable<DragStart> OnDragStart => _onStart;
        public IObservable<DragUpdate> OnDragUpdate => _onUpdate;
        public IObservable<DragEnd> OnDragEnd => _onEnd;

        public void SetInputSource(IInputSource source) => _input = source;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            if (_input == null) _input = new MouseInput();
        }

        private void Update()
        {
            if (_camera == null || _input == null) return;

            if (!_dragging && _input.Down(out var pDown)) TryBeginDrag(pDown);
            if (_dragging && _input.Hold(out var pHold)) UpdateDrag(pHold);
            if (_dragging && _input.Up(out var pUp)) EndDrag(pUp);
        }

        private void TryBeginDrag(Vector2 screenPos)
        {
            var ray = _camera.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out var hit, _rayDistance, _draggableLayer)) return;

            _dragTarget = hit.transform;
            _baseY = _dragTarget.position.y;
            _dragPlane = new Plane(Vector3.up, new Vector3(0f, _baseY, 0f));

            if (!ScreenToPlane(screenPos, out var world)) return;
            _offset = _dragTarget.position - world;
            _dragging = true;
            _onStart.OnNext(new DragStart(_dragTarget, screenPos, world, _baseY));
        }

        private void UpdateDrag(Vector2 screenPos)
        {
            if (!ScreenToPlane(screenPos, out var world)) return;
            _onUpdate.OnNext(new DragUpdate(_dragTarget, screenPos, world));
        }

        private void EndDrag(Vector2 screenPos)
        {
            if (!ScreenToPlane(screenPos, out var world)) world = _dragTarget.position;
            _onEnd.OnNext(new DragEnd(_dragTarget, screenPos, world));
            _dragTarget = null;
            _dragging = false;
        }

        private bool ScreenToPlane(Vector2 screenPos, out Vector3 world)
        {
            var ray = _camera.ScreenPointToRay(screenPos);
            if (_dragPlane.Raycast(ray, out var enter)) { world = ray.GetPoint(enter); return true; }
            world = default; return false;
        }
    }
}
