using System;
using System.Collections.Generic;

namespace StrategyBook
{
    /// <summary>
    /// 3×3 배치 규칙. 칸 번호는 위에서 아래로 세 줄, 열은 0 뒷줄 · 1 가운데 · 2 앞줄(적과 가까움).
    /// </summary>
    public class FormationBoard
    {
        public const int CellCount = 9;
        public const int MaxPlaced = 4;

        public enum PlaceResult { Unchanged, Placed, Moved, Full }

        private static readonly int[] Front = { 5, 2, 8 }, Middle = { 4, 1, 7 }, Back = { 3, 0, 6 };

        private string[] cells = new string[CellCount];

        public string this[int index] => cells[index];
        public int IndexOf(string id) => string.IsNullOrEmpty(id) ? -1 : Array.IndexOf(cells, id);
        public bool Contains(string id) => IndexOf(id) >= 0;
        public string[] Copy() => (string[])cells.Clone();

        public int Count
        {
            get
            {
                int n = 0;
                foreach (string c in cells) if (!string.IsNullOrEmpty(c)) n++;
                return n;
            }
        }

        public void Set(string[] source)
        {
            for (int i = 0; i < CellCount; i++)
                cells[i] = source != null && i < source.Length && !string.IsNullOrEmpty(source[i]) ? source[i] : null;
        }

        public void Clear() => cells = new string[CellCount];

        public void Remove(string id)
        {
            int i = IndexOf(id);
            if (i >= 0) cells[i] = null;
        }

        /// <summary>빈 칸이면 놓고, 용병이 있으면 바꾼다. 4명이 찼으면 빈 칸에는 새로 놓을 수 없다.</summary>
        public PlaceResult Place(string id, int target)
        {
            int from = IndexOf(id);
            if (from == target) return PlaceResult.Unchanged;
            string old = cells[target];
            if (from < 0 && old == null && Count >= MaxPlaced) return PlaceResult.Full;

            cells[target] = id;
            if (from < 0) return PlaceResult.Placed;
            cells[from] = old;
            return PlaceResult.Moved;
        }

        /// <summary>직업에 맞는 줄. 군단병·검투사는 앞줄, 암살자는 가운데, 나머지는 뒷줄 (직업 번호는 용병 데이터 기준)</summary>
        public static int[] GoodCells(int classId)
        {
            switch (classId)
            {
                case 1:
                case 8: return Front;
                case 6: return Middle;
                default: return Back;
            }
        }

        public int BestCell(int classId)
        {
            foreach (int[] group in new[] { GoodCells(classId), Middle, Back, Front })
                foreach (int i in group)
                    if (cells[i] == null) return i;
            return -1;
        }

        /// <summary>건강한 용병부터 레벨이 높은 순서로 4명을 맞는 줄에 놓는다.</summary>
        public void AutoPlace(IEnumerable<StrategyUnit> units)
        {
            var sorted = new List<StrategyUnit>(units);
            var order = new Dictionary<StrategyUnit, int>();
            foreach (StrategyUnit u in sorted) order[u] = order.Count;
            sorted.Sort((a, b) => a.Injury != b.Injury ? a.Injury.CompareTo(b.Injury)
                : a.Level != b.Level ? b.Level.CompareTo(a.Level) : order[a].CompareTo(order[b]));

            Clear();
            for (int i = 0; i < sorted.Count && i < MaxPlaced; i++)
                cells[BestCell(sorted[i].ClassId)] = sorted[i].Id;
        }

        public bool SameAs(string[] other)
        {
            for (int i = 0; i < CellCount; i++)
                if ((cells[i] ?? "") != (other != null && i < other.Length ? other[i] ?? "" : "")) return false;
            return true;
        }
    }
}
