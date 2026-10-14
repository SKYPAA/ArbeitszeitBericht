namespace ArbeitszeitBericht.Helpers
{
    /// <summary>
    /// The undo/redo history of the day editor. A snapshot is the list of (time text, project text) of
    /// all rows. Snapshots are taken at commit points (a field loses focus, a row is added/inserted/
    /// deleted, "Jetzt", a suggestion is applied), never per keystroke. Pure, so it can be tested.
    /// </summary>
    public sealed class EditorUndoStack
    {
        public const int Capacity = 100;

        private readonly List<IReadOnlyList<(string Time, string Project)>> _undo = new();
        private readonly List<IReadOnlyList<(string Time, string Project)>> _redo = new();

        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;
        public int UndoCount => _undo.Count;
        public int RedoCount => _redo.Count;

        /// <summary>
        /// Records the state BEFORE a change as an undo step. A new change ends the redo branch, and
        /// the oldest steps are dropped once there are more than <see cref="Capacity"/>.
        /// </summary>
        public void Commit(IReadOnlyList<(string Time, string Project)> stateBeforeTheChange)
        {
            _undo.Add(stateBeforeTheChange);
            if (_undo.Count > Capacity)
            {
                _undo.RemoveAt(0);
            }
            _redo.Clear();
        }

        /// <summary>
        /// The state to go back to, or null when there is none. <paramref name="current"/> (the state being
        /// left) becomes the redo step.
        /// </summary>
        public IReadOnlyList<(string Time, string Project)>? Undo(IReadOnlyList<(string Time, string Project)> current)
        {
            if (_undo.Count == 0) return null;

            var restored = _undo[^1];
            _undo.RemoveAt(_undo.Count - 1);
            _redo.Add(current);
            return restored;
        }

        /// <summary>The state to go forward to, or null; <paramref name="current"/> becomes an undo step again.</summary>
        public IReadOnlyList<(string Time, string Project)>? Redo(IReadOnlyList<(string Time, string Project)> current)
        {
            if (_redo.Count == 0) return null;

            var restored = _redo[^1];
            _redo.RemoveAt(_redo.Count - 1);
            _undo.Add(current);
            return restored;
        }

        public void Clear()
        {
            _undo.Clear();
            _redo.Clear();
        }

        /// <summary>Whether two snapshots hold the same rows (ordinal text comparison, in order).</summary>
        public static bool AreEqual(IReadOnlyList<(string Time, string Project)>? a, IReadOnlyList<(string Time, string Project)>? b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Count != b.Count) return false;

            for (int i = 0; i < a.Count; i++)
            {
                if (!string.Equals(a[i].Time, b[i].Time, StringComparison.Ordinal)
                    || !string.Equals(a[i].Project, b[i].Project, StringComparison.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
