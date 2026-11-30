using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SVNAssist.Navigation
{
    public enum ChangeKind { Added, Modified, Deleted }

    /// <summary>Un blocco modificato rispetto a BASE. Righe 0-based; <c>Start</c>/<c>Count</c> nel testo attuale, <c>Old*</c> nella BASE.</summary>
    public readonly struct ChangeHunk
    {
        public ChangeHunk(ChangeKind kind, int start, int count, int oldStart, int oldCount, bool atEnd)
        {
            Kind = kind; Start = start; Count = count; OldStart = oldStart; OldCount = oldCount; AtEnd = atEnd;
        }

        public ChangeKind Kind { get; }
        public int Start { get; }
        public int Count { get; }
        public int OldStart { get; }
        public int OldCount { get; }
        /// <summary>Cancellazione oltre l'ultima riga: il segno va sotto <c>Start</c> invece che sopra.</summary>
        public bool AtEnd { get; }
        /// <summary>Ultima riga su cui si disegna (una cancellazione occupa la sola riga <c>Start</c>).</summary>
        public int Last => Start + Math.Max(Count, 1) - 1;
    }

    /// <summary>Logica pura delle barre di modifica nell'editor (condivisa host/test).</summary>
    public static class ChangeBars
    {
        /// <summary>Oltre questi limiti niente barre.</summary>
        public const int MaxLines = 50000;
        public const int MaxChars = 5 * 1024 * 1024;

        /// <summary>Solo "\n" come fine riga, anche in fondo: eol-style e ultima riga senza a capo non diventano modifiche.</summary>
        public static string Normalize(string text)
        {
            if (text.Length == 0) return text;
            var s = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u0085', '\n').Replace('\u2028', '\n').Replace('\u2029', '\n');
            return s[s.Length - 1] == '\n' ? s : s + "\n";
        }

        /// <summary>Byte della BASE nell'encoding del documento; il BOM, se c'e', vince e non finisce nel testo.</summary>
        public static string Decode(byte[] data, Encoding documentEncoding)
        {
            using (var reader = new StreamReader(new MemoryStream(data), documentEncoding, true))
                return reader.ReadToEnd();
        }

        /// <summary>Da una differenza per righe (vecchio, nuovo) al blocco da disegnare in un testo di <paramref name="lineCount"/> righe.</summary>
        public static ChangeHunk Classify(int oldStart, int oldCount, int newStart, int newCount, int lineCount)
        {
            var kind = oldCount == 0 ? ChangeKind.Added : newCount == 0 ? ChangeKind.Deleted : ChangeKind.Modified;
            var start = Math.Max(0, Math.Min(newStart, lineCount - 1));
            var count = Math.Max(0, Math.Min(newCount, lineCount - start));
            return new ChangeHunk(kind, start, count, oldStart, oldCount, kind == ChangeKind.Deleted && newStart >= lineCount);
        }

        /// <summary>Indice del primo blocco che tocca le righe first..last (blocchi ordinati e disgiunti), -1 se nessuno.</summary>
        public static int Find(IReadOnlyList<ChangeHunk> hunks, int first, int last)
        {
            int lo = 0, hi = hunks.Count;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (hunks[mid].Last < first) lo = mid + 1; else hi = mid;
            }
            return lo < hunks.Count && hunks[lo].Start <= last ? lo : -1;
        }

        /// <summary>Intervallo 1-based da passare a "Revert Selected Changes" (cancellazione: la riga che segue il punto).</summary>
        public static (int From, int To) RevertRange(ChangeHunk h) => (h.Start + 1, h.Last + 1);

        /// <summary>Le vecchie righe del blocco per il tooltip, troncate in altezza e larghezza.</summary>
        public static string Preview(string baseText, int oldStart, int oldCount, int maxLines = 15, int maxColumns = 120)
        {
            var lines = baseText.Split('\n');
            var sb = new StringBuilder();
            for (var i = oldStart; i < oldStart + Math.Min(oldCount, maxLines) && i < lines.Length; i++)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(lines[i].Length > maxColumns ? lines[i].Substring(0, maxColumns) + "…" : lines[i]);
            }
            if (oldCount > maxLines) sb.Append("\n…");
            return sb.ToString();
        }

        /// <summary>
        /// Data di <c>.svn/wc.db</c> sopra il file (0 se non c'e'): cambia con commit, update e revert, non con status o export.
        /// Finche' e' uguale la BASE non va richiesta di nuovo.
        /// </summary>
        public static long Stamp(string file)
        {
            for (var d = Path.GetDirectoryName(file); !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d))
            {
                var db = Path.Combine(d, ".svn", "wc.db");
                if (File.Exists(db)) return File.GetLastWriteTimeUtc(db).Ticks;
            }
            return 0;
        }
    }
}
