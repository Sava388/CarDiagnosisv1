using UnityEngine;
using UnityEngine.InputSystem;

namespace Diagnoz
{
    // RC3. Курсор виден и свободен всё время, кроме поворота обзора (зажатое колёсико или ПКМ).
    // На время поворота курсор захватывается, после отпускания возвращается туда, где был.
    public static class CursorGrab
    {
        private static bool held;
        private static Vector2 saved;
        private static int warpFrames;

        public static bool Held => held;

        public static void Set(bool want)
        {
            if (!Application.isFocused) want = false;
            Mouse mouse = Mouse.current;
            if (want && !held)
            {
                if (mouse != null) saved = mouse.position.ReadValue();
                Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
                held = true;
            }
            else if (!want && held)
            {
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                held = false; warpFrames = 2;   // после снятия захвата ОС может поставить курсор в центр
            }
            if (!held && warpFrames > 0)
            {
                warpFrames--;
                if (mouse != null) mouse.WarpCursorPosition(saved);
            }
            if (!held && (Cursor.lockState != CursorLockMode.None || !Cursor.visible))
            { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        public static void Release()
        {
            held = false; warpFrames = 0;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
    }
}
