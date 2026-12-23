using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Striker
{
    public sealed class TouchKey : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Action<bool> Changed;
        int? pointer;
        public void OnPointerDown(PointerEventData data)
        {
            if (pointer.HasValue) return;
            pointer = data.pointerId;
            transform.localScale = Vector3.one * .89f;
            Changed(true);
        }
        public void OnPointerExit(PointerEventData data) => OnPointerUp(data);
        public void OnPointerUp(PointerEventData data)
        {
            if (data.pointerId == pointer) Release();
        }
        void OnDisable() => Release();
        void Release()
        {
            if (!pointer.HasValue) return;
            pointer = null;
            transform.localScale = Vector3.one;
            Changed(false);
        }
    }
}
