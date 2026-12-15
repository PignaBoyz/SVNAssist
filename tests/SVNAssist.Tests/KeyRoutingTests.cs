using SVNAssist.Navigation;

namespace SVNAssist.Tests;

/// <summary>Tasti del pannello WebView2: quali vanno a Visual Studio e quali restano alla pagina (KeyRouting, logica pura).</summary>
public class KeyRoutingTests
{
    private const int P = 0x50, Q = 0x51, T = 0x54, A = 0x41, C = 0x43, V = 0x56, Z = 0x5A, F5 = 0x74, F10 = 0x79, F12 = 0x7B,
        Enter = 0x0D, Space = 0x20, Left = 0x25, Home = 0x24, Back = 0x08, Delete = 0x2E, Tab = 0x09, Esc = 0x1B,
        Num5 = 0x65, Ctrl = 0x11, Menu = 0x12, Shift = 0x10, Digit3 = 0x33, Oem1 = 0xBA;

    [Theory]
    [InlineData(P, true, false, false)]    // Ctrl+P: ricerca codice (il bug)
    [InlineData(Q, true, false, false)]    // Ctrl+Q: ricerca
    [InlineData(T, true, false, true)]     // Ctrl+Maiusc+T
    [InlineData(Tab, true, false, false)]  // Ctrl+Tab: cambio finestra
    [InlineData(F5, false, false, false)]
    [InlineData(F12, false, false, false)]
    [InlineData(F5, false, false, true)]   // Maiusc+F5
    [InlineData(F10, true, false, false)]
    [InlineData(P, false, true, false)]    // Alt+P: menu di VS
    public void ToVs(int vk, bool ctrl, bool alt, bool shift) => Assert.True(KeyRouting.ForwardToVs(vk, ctrl, alt, shift));

    [Theory]
    [InlineData(A, true, false, false)]    // modifica del testo e selezione
    [InlineData(C, true, false, false)]
    [InlineData(V, true, false, false)]
    [InlineData(Z, true, false, true)]     // Ctrl+Maiusc+Z (ripeti)
    [InlineData(Enter, true, false, false)]  // Ctrl+Invio: commit
    [InlineData(Space, true, false, false)]  // Ctrl+Spazio: alterna la riga
    [InlineData(Left, true, false, false)]
    [InlineData(Home, true, false, true)]
    [InlineData(Back, true, false, false)]
    [InlineData(Delete, true, false, false)]
    [InlineData(F10, false, false, true)]  // Maiusc+F10: menu contestuale
    [InlineData(P, false, false, false)]   // lettera semplice
    [InlineData(Enter, false, false, false)]
    [InlineData(Esc, false, false, false)]
    [InlineData(Left, false, false, true)]
    [InlineData(Digit3, true, true, false)]  // AltGr+3 = # sulla tastiera italiana (Ctrl+Alt)
    [InlineData(Oem1, true, true, false)]    // AltGr+è = [ 
    [InlineData(Q, true, true, false)]       // AltGr+Q = @
    [InlineData(Num5, false, true, false)]   // Alt+tastierino: codice carattere
    [InlineData(Ctrl, true, false, false)]   // solo un modificatore
    [InlineData(Menu, false, true, false)]
    [InlineData(Shift, false, false, true)]
    public void ToPage(int vk, bool ctrl, bool alt, bool shift) => Assert.False(KeyRouting.ForwardToVs(vk, ctrl, alt, shift));
}
