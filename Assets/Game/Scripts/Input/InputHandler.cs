using UnityEngine;

namespace Game
{
    [DisallowMultipleComponent]
    public sealed class InputHandler : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private LayerMask _draggableLayer;
        [SerializeField] private LayerMask _cellLayer;
        [SerializeField] private float _dragLerp = 25f;
        [SerializeField] private float _liftHeight = 0.3f;
        [SerializeField] private float _rayDistance = 200f;

        private IInputSource _input;
        private Transform _dragTarget;
        private Plane _dragPlane;
        private Vector3 _offset;
        private float _baseY;
        private bool _dragging;

        private Vector3 _startPos;
        private HexCell _startCell;
        private HexCell _hoverCell;

        public void SetInputSource(IInputSource source) => _input = source;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            if (_input == null) _input = new MouseInput();
        }

        private void Update()
        {
            if (_camera == null || _input == null) return;
            if (_input.Down(out var p)) TryBeginDrag(p);
            if (_dragging && _input.Hold(out p)) UpdateDrag(p);
            if (_dragging && _input.Up(out p)) EndDrag();
        }

        private void TryBeginDrag(Vector2 screenPos)
        {
            var ray = _camera.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out var hit, _rayDistance, _draggableLayer)) return;

            _dragTarget = hit.transform;
            _startPos = _dragTarget.position;
            _baseY = _dragTarget.position.y;
            _dragPlane = new Plane(Vector3.up, new Vector3(0f, _baseY, 0f));

            _startCell = FindCellUnder(_dragTarget.position);
            _startCell?.ReleaseIf(_dragTarget);

            if (!ScreenToPlane(screenPos, out var world)) return;
            _offset = _dragTarget.position - world;

            _hoverCell = null;
            _dragging = true;
        }

        private void UpdateDrag(Vector2 screenPos)
        {
            if (!ScreenToPlane(screenPos, out var world)) return;

            var target = _dragTarget.position;
            target.x = world.x + _offset.x;
            target.z = world.z + _offset.z;
            target.y = _baseY + _liftHeight;
            _dragTarget.position = Vector3.Lerp(_dragTarget.position, target, Time.deltaTime * _dragLerp);

            _hoverCell = RaycastCell(screenPos);
        }

        private void EndDrag()
        {
            if (_hoverCell != null && !_hoverCell.IsOccupied && _hoverCell.TryOccupy(_dragTarget))
            {
                var snap = _hoverCell.SnapPosition;
                snap.y = _baseY;
                _dragTarget.position = snap;
            }
            else
            {
                _dragTarget.position = _startPos;
                _startCell?.TryOccupy(_dragTarget);
            }

            _dragTarget = null;
            _hoverCell = null;
            _startCell = null;
            _dragging = false;
        }

        private HexCell RaycastCell(Vector2 screenPos)
        {
            var ray = _camera.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out var hit, _rayDistance, _cellLayer))
                return hit.collider.GetComponentInParent<HexCell>();
            return null;
        }

        private HexCell FindCellUnder(Vector3 worldPos)
        {
            var origin = worldPos + Vector3.up * 0.01f;
            if (Physics.Raycast(origin, Vector3.down, out var hit, _rayDistance, _cellLayer))
                return hit.collider.GetComponentInParent<HexCell>();
            return null;
        }

        private bool ScreenToPlane(Vector2 screenPos, out Vector3 world)
        {
            var ray = _camera.ScreenPointToRay(screenPos);
            if (_dragPlane.Raycast(ray, out var enter))
            {
                world = ray.GetPoint(enter);
                return true;
            }
            world = default;
            return false;
        }
    }
}
