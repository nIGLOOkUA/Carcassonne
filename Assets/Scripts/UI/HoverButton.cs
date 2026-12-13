using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Carcassonne {
    // Показує наведення, навіть коли кнопка вже має фокус.
    public sealed class HoverButton : Button {
        private bool _pointerOver;

        public override void OnPointerEnter(PointerEventData eventData) {
            _pointerOver = true;
            base.OnPointerEnter(eventData);
        }

        public override void OnPointerExit(PointerEventData eventData) {
            _pointerOver = false;
            base.OnPointerExit(eventData);
        }

        protected override void OnDisable() {
            _pointerOver = false;
            base.OnDisable();
        }

        protected override void DoStateTransition(SelectionState state, bool instant) {
            if (state == SelectionState.Selected && _pointerOver)
                state = SelectionState.Highlighted;

            base.DoStateTransition(state, instant);
        }
    }
}
