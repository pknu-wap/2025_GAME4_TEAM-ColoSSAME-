using System.Collections.Generic;

namespace Ending
{
    /// <summary>책에 숨은 글. 장면 종류마다 3개씩 있고, 같은 리그에서는 늘 같은 글이 나온다.</summary>
    public class EndingNotes
    {
        private const int Variants = 3;

        // 답글을 한 사람이 아니라 모두가 쓴 것
        private static readonly HashSet<string> ByEveryone = new() { "streak_1" };

        private readonly System.Random random;
        private readonly List<string> writers;
        private readonly Dictionary<MomentKind, int> next = new();
        private int writer;

        public EndingNotes(string signature, List<string> names)
        {
            uint seed = 2166136261;
            foreach (char c in signature) seed = (seed ^ c) * 16777619;
            random = new System.Random((int)(seed & 0x7fffffff));

            writers = new List<string>(names);
            for (int i = writers.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (writers[i], writers[j]) = (writers[j], writers[i]);
            }
        }

        public (string body, string author, string reply, string replier) Pick(Moment moment)
        {
            if (!next.TryGetValue(moment.Kind, out int index)) index = random.Next(Variants);
            next[moment.Kind] = index + 1;
            string key = moment.Kind.ToString().ToLowerInvariant() + "_" + (index % Variants + 1);
            string foe = Loc.TeamName(moment.Opponent), everyone = Loc.Get("ending_everyone");
            string author = Writer(everyone);
            string replier = ByEveryone.Contains(key) || writers.Count < 2 ? everyone : Writer(everyone);
            return (Loc.Get("ending_note_" + key, foe), author, Loc.Get("ending_reply_" + key, foe), replier);
        }

        private string Writer(string fallback) => writers.Count == 0 ? fallback : writers[writer++ % writers.Count];
    }
}
