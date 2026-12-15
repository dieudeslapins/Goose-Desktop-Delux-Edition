using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class sks92j3qSIIS
{
    public static int SHH;

    private static bool hasAppliedState;
    private static bool lastState;
    private static IntPtr lastHandle;

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, uint dwNewLong);

    /// <summary>
    /// Optimisation : n'appelle SetWindowLong que lorsque l'etat ou la fenetre change,
    /// au lieu de l'appeler 120 fois par seconde.
    /// </summary>
    public static void swb(bool ib)
    {
        IntPtr handle = Application.OpenForms[0].Handle;
        if (hasAppliedState && ib == lastState && handle == lastHandle)
        {
            return;
        }

        uint num = ((!ib) ? 32u : 0u);
        SetWindowLong(handle, -20, 0x80000 | num | 0x8000000);

        hasAppliedState = true;
        lastState = ib;
        lastHandle = handle;
    }
}
