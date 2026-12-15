namespace SVNAssist.Navigation
{
    /// <summary>
    /// Tastiera nei pannelli WebView2 (logica pura, condivisa host/test): quali tasti, premuti con il focus nella pagina,
    /// vanno rimandati a Visual Studio (scorciatoie globali: Ctrl+P, Ctrl+Q, Ctrl+Shift+F, F5...) e quali restano alla pagina.
    /// </summary>
    public static class KeyRouting
    {
        private const int VkBack = 0x08, VkEnter = 0x0D, VkShift = 0x10, VkMenu = 0x12,
            VkSpace = 0x20, VkPageUp = 0x21, VkEnd = 0x23, VkDown = 0x28, VkInsert = 0x2D, VkDelete = 0x2E,
            VkA = 0x41, VkC = 0x43, VkV = 0x56, VkX = 0x58, VkY = 0x59, VkZ = 0x5A,
            VkNumpad0 = 0x60, VkNumpad9 = 0x69, VkF1 = 0x70, VkF10 = 0x79, VkF12 = 0x7B,
            VkLShift = 0xA0, VkRMenu = 0xA5;

        /// <summary>
        /// True se il tasto va offerto a Visual Studio prima della pagina.
        /// Alla pagina restano: lettere e simboli (anche con AltGr, che arriva come Ctrl+Alt: serve per # @ [ ] { } nel messaggio),
        /// la modifica del testo (Ctrl+A/C/V/X/Z/Y, Ctrl+frecce/Home/End/Back/Canc/Ins), Ctrl+Invio e Ctrl+Spazio usati dall'interfaccia, Maiusc+F10 (menu).
        /// </summary>
        /// <param name="vk">Codice di tasto virtuale (VK_*).</param>
        public static bool ForwardToVs(int vk, bool ctrl, bool alt, bool shift)
        {
            if (vk >= VkShift && vk <= VkMenu) return false;     // solo un modificatore premuto
            if (vk >= VkLShift && vk <= VkRMenu) return false;   // idem, versione destra/sinistra
            if (ctrl && alt) return false;                        // AltGr: caratteri della tastiera, non scorciatoie

            if (vk >= VkF1 && vk <= VkF12)
            {
                if (vk == VkF10 && shift && !ctrl && !alt) return false;   // Maiusc+F10: menu contestuale della pagina
                return true;
            }

            if (alt) return !(vk >= VkNumpad0 && vk <= VkNumpad9);        // Alt+tastierino numerico = codice carattere
            if (!ctrl) return false;                                       // lettere, Invio, Esc, frecce, Maiusc+...: pagina

            // Ctrl senza Alt: modifica del testo e comandi della pagina restano alla pagina.
            if (vk == VkA || vk == VkC || vk == VkV || vk == VkX || vk == VkY || vk == VkZ) return false;
            if (vk == VkEnter || vk == VkSpace || vk == VkBack || vk == VkDelete || vk == VkInsert) return false;
            if (vk >= VkPageUp && vk <= VkDown) return false;  // PagSu/PagGiu/Fine/Home/frecce
            return true;                                       // tutto il resto (Ctrl+P, Ctrl+Q, Ctrl+Tab...): a VS
        }
    }
}
