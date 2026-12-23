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

        /// <summary>
        /// Sostituzione che riporta a BASE un blocco (righe 0-based), o le sole righe <paramref name="from"/>..<paramref name="to"/> del testo attuale.
        /// Le righe si contano come nell'editor: un testo che finisce con un a capo ha un'ultima riga vuota. Null se la selezione non tocca il blocco.
        /// shortcut: la i-esima riga nuova si accoppia con la i-esima vecchia (le vecchie in piu' con l'ultima), un allineamento fine se non basta.
        /// </summary>
        public static (int Start, int Length, string Text)? RevertEdit(string work, string baseText, int oldStart, int oldCount, int newStart, int newCount, int from = 0, int to = int.MaxValue)
        {
            List<int> w = LineStarts(work), b = LineStarts(baseText);
            newStart = Math.Max(0, Math.Min(newStart, w.Count));
            newCount = Math.Max(0, Math.Min(newCount, w.Count - newStart));
            oldStart = Math.Max(0, Math.Min(oldStart, b.Count));
            oldCount = Math.Max(0, Math.Min(oldCount, b.Count - oldStart));

            int first = newStart, end = newStart + newCount, oldFirst = oldStart, oldEnd = oldStart + oldCount;
            if (newCount == 0)
            {
                if (from > newStart || to < newStart - 1) return null; // cancellazione: basta sfiorarla
            }
            else
            {
                if (to < newStart || from >= end) return null;
                int a = Math.Max(from, newStart) - newStart, z = Math.Min(to, end - 1) - newStart;
                first = newStart + a;
                end = newStart + z + 1;
                oldFirst = oldStart + Math.Min(a, oldCount);
                oldEnd = z == newCount - 1 ? oldEnd : oldStart + Math.Min(z + 1, oldCount);
            }

            int start = first < w.Count ? w[first] : work.Length, stop = end < w.Count ? w[end] : work.Length;
            var workBreak = FirstBreak(work, w);
            var baseBreak = FirstBreak(baseText, b);
            var eol = baseBreak.Length > 0 && (workBreak.Length == 0 || UsesBreak(work, w, baseBreak)) ? baseBreak : workBreak.Length > 0 ? workBreak : "\r\n";
            var sb = new StringBuilder();
            for (var i = oldFirst; i < oldEnd; i++)
            {
                var lineEnd = i + 1 < b.Count ? b[i + 1] : baseText.Length;
                sb.Append(baseText, b[i], lineEnd - BreakLength(baseText, b[i], lineEnd) - b[i]);
                if (i + 1 < b.Count) sb.Append(eol);
            }

            if (end < w.Count)
            {
                if (oldEnd > oldFirst && oldEnd == b.Count) sb.Append(eol); // l'ultima riga di BASE finisce in mezzo al testo
            }
            else if (first >= w.Count)
            {
                sb.Insert(0, eol); // in coda all'ultima riga, che non ha a capo
            }
            else if (BreakLength(baseText, 0, baseText.Length) == 0)
            {
                // si arriva in fondo e BASE non finisce con un a capo: niente riga vuota in piu'
                if (sb.Length > 0 && oldEnd < b.Count) sb.Length -= eol.Length;
                else if (oldEnd == oldFirst && start > 0) start -= BreakLength(work, 0, start);
            }

            return (start, stop - start, sb.ToString());
        }

        /// <summary>Inizio di ogni riga, con gli stessi a capo dell'editor.</summary>
        private static List<int> LineStarts(string text)
        {
            var starts = new List<int> { 0 };
            for (var i = 0; i < text.Length; i++)
            {
                if (!IsBreak(text[i])) continue;
                if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                starts.Add(i + 1);
            }
            return starts;
        }

        private static bool IsBreak(char c) => c == '\n' || c == '\r' || c == '\u0085' || c == '\u2028' || c == '\u2029';

        /// <summary>Lunghezza dell'a capo che chiude il tratto start..end; 0 se non c'e'.</summary>
        private static int BreakLength(string text, int start, int end)
        {
            if (end <= start || !IsBreak(text[end - 1])) return 0;
            return text[end - 1] == '\n' && end - 2 >= start && text[end - 2] == '\r' ? 2 : 1;
        }

        private static bool UsesBreak(string text, List<int> starts, string br)
        {
            for (var i = 1; i < starts.Count; i++)
                if (BreakLength(text, starts[i - 1], starts[i]) == br.Length && string.CompareOrdinal(text, starts[i] - br.Length, br, 0, br.Length) == 0) return true;
            return false;
        }

        private static string FirstBreak(string text, List<int> starts)
        {
            if (starts.Count < 2) return "";
            var n = BreakLength(text, 0, starts[1]);
            return text.Substring(starts[1] - n, n);
        }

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
