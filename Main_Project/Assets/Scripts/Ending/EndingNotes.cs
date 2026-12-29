using System.Collections.Generic;
using System.Linq;

namespace Ending
{
    /// <summary>책에 숨은 글. 장면 종류마다 5개씩 있고, 같은 리그에서는 늘 같은 글이 나온다.</summary>
    public class EndingNotes
    {
        private const int Variants = 5;

        // 답글을 한 사람이 아니라 모두가 쓴 것
        private static readonly HashSet<string> ByEveryone = new() { "streak_1" };

        private readonly System.Random random;
        private readonly List<string> writers;
        private readonly Dictionary<MomentKind, int> next = new();
        private readonly Dictionary<string, int> written = new();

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

        /// <summary>fighters는 그 장면에 출전한 용병 이름. 비어 있으면 지금 있는 용병 중에서 쓴 사람을 고른다.</summary>
        public (string body, string author, string reply, string replier) Pick(Moment moment, List<string> fighters)
        {
            if (!next.TryGetValue(moment.Kind, out int index)) index = random.Next(Variants);
            next[moment.Kind] = index + 1;
            string key = moment.Kind.ToString().ToLowerInvariant() + "_" + (index % Variants + 1);
            string foe = Loc.TeamName(moment.Opponent), everyone = Loc.Get("ending_everyone");
            List<string> names = fighters.Count > 0 ? fighters : writers;
            string author = Writer(names, null) ?? everyone;
            string replier = ByEveryone.Contains(key) ? everyone : Writer(names, author) ?? everyone;
            return (Loc.Get("ending_note_" + key, foe), author, Loc.Get("ending_reply_" + key, foe), replier);
        }

        // 덜 쓴 사람부터 고르고, 쓴 횟수가 같으면 섞어 둔 순서를 따른다
        private string Writer(List<string> names, string except)
        {
            string name = names.Where(n => n != except).OrderBy(n => written.GetValueOrDefault(n)).ThenBy(Order).FirstOrDefault();
            if (name != null) written[name] = written.GetValueOrDefault(name) + 1;
            return name;
        }

        // 이미 떠난 용병은 섞어 둔 목록에 없으므로 맨 뒤에 둔다
        private int Order(string name)
        {
            int index = writers.IndexOf(name);
            return index < 0 ? writers.Count : index;
        }
    }
}
