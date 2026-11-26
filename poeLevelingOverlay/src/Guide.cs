using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace PoeLevelingOverlay
{
    enum Seg { Plain, Zone, Boss, Npc, Quest, Waypoint, Portal, Trial }

    /// <summary>A stretch of step text that shares one colour.</summary>
    class Run
    {
        public string Text;
        public Seg Kind;
        public bool Optional;
    }

    class Step
    {
        public List<Run> Runs = new List<Run>();
    }

    class Act
    {
        public string Name;
        public List<Step> Steps = new List<Step>();
    }

    static class Guide
    {
        /// <summary>
        /// Loads guide.txt from beside the exe if the player has put one there,
        /// otherwise the copy built into the exe.
        /// </summary>
        public static List<Act> Load(string overridePath)
        {
            if (File.Exists(overridePath))
            {
                try
                {
                    List<Act> custom = Parse(File.ReadAllText(overridePath, Encoding.UTF8));
                    if (custom.Count > 0) return custom;
                }
                catch (IOException) { }
            }

            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("guide.txt"))
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
            {
                return Parse(r.ReadToEnd());
            }
        }

        static List<Act> Parse(string text)
        {
            List<Act> acts = new List<Act>();
            Act current = null;

            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;

                if (line[0] == '[' && line[line.Length - 1] == ']')
                {
                    current = new Act();
                    current.Name = line.Substring(1, line.Length - 2).Trim();
                    acts.Add(current);
                    continue;
                }

                if (current == null) continue;

                Step step = new Step();
                int pos = 0;
                ParseRuns(line, ref pos, Seg.Plain, false, false, step.Runs);
                if (step.Runs.Count > 0) current.Steps.Add(step);
            }

            acts.RemoveAll(delegate(Act a) { return a.Steps.Count == 0; });
            return acts;
        }

        // Reads text up to the closing brace of the tag we are inside (or to the
        // end of the line at the top level). Tags nest: {optional:do {trial:trial}}.
        static void ParseRuns(string s, ref int i, Seg kind, bool optional, bool nested, List<Run> output)
        {
            StringBuilder sb = new StringBuilder();

            while (i < s.Length)
            {
                char c = s[i];

                if (c == '{')
                {
                    int colon = s.IndexOf(':', i);
                    string tag = colon > i ? s.Substring(i + 1, colon - i - 1) : null;
                    Seg tagKind;
                    bool tagOptional;
                    if (tag != null && TryMapTag(tag, out tagKind, out tagOptional))
                    {
                        Flush(sb, kind, optional, output);
                        i = colon + 1;
                        ParseRuns(s, ref i, tagOptional ? kind : tagKind, optional || tagOptional, true, output);
                        continue;
                    }
                }

                if (c == '}' && nested)
                {
                    i++;
                    break;
                }

                sb.Append(c);
                i++;
            }

            Flush(sb, kind, optional, output);
        }

        static void Flush(StringBuilder sb, Seg kind, bool optional, List<Run> output)
        {
            if (sb.Length == 0) return;
            Run run = new Run();
            run.Text = sb.ToString();
            run.Kind = kind;
            run.Optional = optional;
            output.Add(run);
            sb.Length = 0;
        }

        static bool TryMapTag(string tag, out Seg kind, out bool optional)
        {
            kind = Seg.Plain;
            optional = false;
            switch (tag)
            {
                case "zone": kind = Seg.Zone; return true;
                case "boss": kind = Seg.Boss; return true;
                case "npc": kind = Seg.Npc; return true;
                case "quest":
                case "quest-title": kind = Seg.Quest; return true;
                case "wp": kind = Seg.Waypoint; return true;
                case "tp": kind = Seg.Portal; return true;
                case "trial": kind = Seg.Trial; return true;
                case "optional": optional = true; return true;
                default: return false;
            }
        }
    }
}
