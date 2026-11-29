using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VisuallySafe
{
    class YaraHit { public string Rule = "", Description = ""; public int Score; }

    /// <summary>
    /// Optional: runs the YARA engine (bin\yara\yara64.exe) with the user's OWN rules in
    /// &lt;data&gt;\rules\*.yar. No rule set is bundled or downloaded, and nothing happens
    /// until the user adds a rule. Rules are compiled into &lt;data&gt;\rules.yarc when a source changes.
    /// </summary>
    class Yara
    {
        readonly string yara, yarac, userDir, compiled;
        string[] precompiled = new string[0];   // rule files already compiled (*.yarc): no compiler and no plaintext rules needed
        bool hasSource;
        public bool Ready { get; private set; }
        public string Status { get; private set; }

        public Yara(string binDir, string dataDir)
        {
            string d = Path.Combine(binDir, "yara");
            yara = Path.Combine(d, "yara64.exe");
            yarac = Path.Combine(d, "yarac64.exe");
            userDir = Path.Combine(dataDir, "rules");
            compiled = Path.Combine(dataDir, "rules.yarc");
            Directory.CreateDirectory(userDir);
            Status = "no rules added";
        }

        /// <summary>Compile the user's rules if needed. Safe to call from a background thread.</summary>
        public void Prepare()
        {
            var user = Directory.GetFiles(userDir, "*.yar").Concat(Directory.GetFiles(userDir, "*.yara")).OrderBy(f => f).ToArray();
            precompiled = Directory.GetFiles(userDir, "*.yarc").OrderBy(f => f).ToArray();
            hasSource = user.Length > 0;
            if (!File.Exists(yara) || (user.Length == 0 && precompiled.Length == 0)) { Ready = false; Status = "no rules added"; return; }
            if (user.Length == 0) { Ready = true; Status = "your compiled rules are on"; return; }
            if (!File.Exists(yarac)) { Ready = precompiled.Length > 0; Status = "compiler missing"; return; }
            DateTime newest = user.Select(File.GetLastWriteTimeUtc).Max();
            string stamp = compiled + ".list", list = string.Join("|", user);
            bool fresh = File.Exists(compiled) && File.GetLastWriteTimeUtc(compiled) >= newest && File.Exists(stamp) && File.ReadAllText(stamp) == list;
            if (!fresh)
            {
                var args = new StringBuilder("-w");
                foreach (string u in user) args.Append(" \"user:" + u + "\"");
                string err;
                if (Run(yarac, args + " \"" + compiled + "\"", 120, out err) != 0) { Ready = precompiled.Length > 0; Status = "your rules have an error"; return; }
                File.WriteAllText(stamp, list);
            }
            Ready = true;
            Status = "your rules are on";
        }

        /// <summary>The strongest matching rule, or null if nothing matches.</summary>
        public YaraHit Scan(string path)
        {
            if (!Ready) return null;
            YaraHit best = null;
            var sets = new System.Collections.Generic.List<string>(precompiled);
            if (hasSource && File.Exists(compiled)) sets.Add(compiled);
            foreach (string set in sets)
            {
            string output;
            if (Run(yara, "-w -m -N -a 20 -C \"" + set + "\" \"" + path + "\"", 30, out output) != 0) continue;
            foreach (string line in output.Split('\n'))
            {
                var m = Regex.Match(line, @"^(\S+)\s+\[(.*)\]\s+");
                if (!m.Success) continue;
                var h = new YaraHit { Rule = m.Groups[1].Value };
                var sc = Regex.Match(m.Groups[2].Value, @"\bscore\s*=\s*""?(\d+)");
                h.Score = sc.Success ? int.Parse(sc.Groups[1].Value) : 70;
                var ds = Regex.Match(m.Groups[2].Value, "\\bdescription\\s*=\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
                h.Description = ds.Success ? ds.Groups[1].Value.Replace("\\\"", "\"") : "";
                if (best == null || h.Score > best.Score) best = h;
            }
            }
            return best;
        }

        static int Run(string exe, string args, int timeoutSec, out string stdout)
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var p = Process.Start(psi))
            {
                p.PriorityClass = ProcessPriorityClass.BelowNormal;
                var err = p.StandardError.ReadToEndAsync();
                var outp = p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(timeoutSec * 1000)) { try { p.Kill(); } catch { } stdout = ""; return -1; }
                stdout = outp.Result + err.Result;
                return p.ExitCode;
            }
        }
    }
}
