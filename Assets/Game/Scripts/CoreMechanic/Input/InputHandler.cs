using UnityEngine;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class InputHandler : MonoBehaviour
    {
        [Header("Camera & Layers")]
        [SerializeField] private Camera _camera;
        [SerializeField] private LayerMask _draggableLayer;
        [SerializeField] private LayerMask _cellLayer;

        [Header("Drag")]
        [SerializeField] private float _dragLerp = 25f;
        [SerializeField] private float _liftHeight = 0.3f;
        [SerializeField] private float _rayDistance = 200f;

        [Header("Tutorial Hand")]
        [SerializeField] private bool _useTutorialHand = true;
        [SerializeField] private TutorialHand _tutorialHand;
        [SerializeField] private Transform _tutorialStackTarget;
        [SerializeField] private Transform _tutorialCellTarget;

        private IInputSource _input;
        private Stack _dragStack;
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

            if (_useTutorialHand && _tutorialHand != null && _tutorialStackTarget != null)
            {
                _tutorialHand.PointToStack(_tutorialStackTarget);
            }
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

            _dragStack = hit.transform.GetComponentInParent<Stack>();
            if (_dragStack == null) return;

            _startPos = _dragStack.transform.position;
            _baseY = _startPos.y;
            _dragPlane = new Plane(Vector3.up, new Vector3(0f, _baseY, 0f));

            _startCell = FindCellUnder(_startPos);
            _startCell?.DetachIf(_dragStack);

            if (!ScreenToPlane(screenPos, out var world)) return;
            _offset = _dragStack.transform.position - world;

            _hoverCell = null;
            _dragging = true;

            if (_useTutorialHand && _tutorialHand != null)
            {
                var cellT = _tutorialCellTarget != null ? _tutorialCellTarget : null;
                if (cellT != null) _tutorialHand.PointToCell(cellT);
            }
        }

        private void UpdateDrag(Vector2 screenPos)
        {
            if (!ScreenToPlane(screenPos, out var world)) return;

            var target = _dragStack.transform.position;
            target.x = world.x + _offset.x;
            target.z = world.z + _offset.z;
            target.y = _baseY + _liftHeight;

            _dragStack.transform.position = Vector3.Lerp(_dragStack.transform.position, target, Time.deltaTime * _dragLerp);
            _hoverCell = RaycastCell(screenPos);
        }

        private void EndDrag()
        {
            bool droppedToCell = false;

            if (_hoverCell != null && !_hoverCell.IsOccupied && _hoverCell.TryAttach(_dragStack))
            {
                var snap = _hoverCell.SnapPosition; snap.y = _baseY;
                _dragStack.transform.position = snap;
                droppedToCell = true;
            }
            else
            {
                _dragStack.transform.position = _startPos;
                _startCell?.TryAttach(_dragStack);
            }

            if (_useTutorialHand && _tutorialHand != null)
            {
                if (droppedToCell)
                {
                    if (_tutorialCellTarget == null || _hoverCell == null || _tutorialCellTarget == _hoverCell.transform)
                        _tutorialHand.Hide();
                }
                else
                {
                    if (_tutorialStackTarget != null) _tutorialHand.PointToStack(_tutorialStackTarget);
                }
            }

            _dragStack = null; _hoverCell = null; _startCell = null; _dragging = false;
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
