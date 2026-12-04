using System.Collections.Generic;
using System.Linq;

namespace ArcadeHub
{
	public static class Notices
	{
		private static readonly List<Dictionary<string, object>> pending = new List<Dictionary<string, object>>();

		public static void Add(string title, string text, string kind)
		{
			lock (pending)
			{
				if (pending.Count < 30)
				{
					pending.Add(new Dictionary<string, object>
					{
						{ "title", title },
						{ "text", text },
						{ "kind", kind }
					});
				}
			}
			Program.Balloon(title, text);
		}

		// Aviso discreto dentro do mimic (sem balão do Windows): para operações de rotina.
		public static void AddQuiet(string title, string text, string kind)
		{
			lock (pending)
			{
				if (pending.Count < 30 && !pending.Any(p => Util.S(p, "title") == title && Util.S(p, "text") == text))
				{
					pending.Add(new Dictionary<string, object> { { "title", title }, { "text", text }, { "kind", kind } });
				}
			}
		}

		public static List<Dictionary<string, object>> Take()
		{
			lock (pending)
			{
				List<Dictionary<string, object>> result = pending.ToList();
				pending.Clear();
				return result;
			}
		}
	}
}
