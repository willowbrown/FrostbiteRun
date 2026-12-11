using System;
using System.IO;
using System.Text;

namespace FrostbiteRun
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // developer tools (no window): write a report file
            //   --probe report.txt   stats for the first seeds of every level
            //   --tune  report.txt   find a verified seed for every level and print the Attempts table
            //   --verify report.txt  check the levels currently in the game
            //   --play report.txt [runs]  a bot plays the real game (icicles + snowflakes) and reports clear rates
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--icon") { IconMaker.WriteIco(args[i + 1]); return; }
                if (args[i] == "--probe") { File.WriteAllText(args[i + 1], Probe()); return; }
                if (args[i] == "--tune") { File.WriteAllText(args[i + 1], Tune()); return; }
                if (args[i] == "--play") { File.WriteAllText(args[i + 1], Playtest.Run(args.Length > i + 2 ? int.Parse(args[i + 2]) : 60)); return; }
                if (args[i] == "--verify") { File.WriteAllText(args[i + 1], Verify()); return; }
            }

            using (var game = new FrostbiteGame(args))
                game.Run();
        }

        static string Probe()
        {
            var sb = new StringBuilder();
            for (int lv = 0; lv < LevelDef.Count; lv++)
            {
                sb.AppendLine("--- level " + (lv + 1));
                for (int a = 0; a < 6; a++)
                {
                    var def = LevelGen.Build(lv, a);
                    var any = LevelVerifier.Verify(def, false);
                    var one = LevelVerifier.Verify(def, true);
                    sb.AppendLine("attempt " + a + ": " + LevelVerifier.Describe(def, any, one));
                }
            }
            return sb.ToString();
        }

        static string Tune()
        {
            var sb = new StringBuilder();
            var table = new int[LevelDef.Count];
            for (int lv = 0; lv < LevelDef.Count; lv++)
            {
                LevelDef def; VerifyResult any, one;
                int attempt = LevelGen.Search(lv, out def, out any, out one);
                table[lv] = attempt < 0 ? 199 : attempt;
                sb.AppendLine((attempt < 0 ? "FALLBACK " : "") + "attempt " + table[lv] + ": " + LevelVerifier.Describe(def, any, one));
            }
            sb.AppendLine();
            sb.AppendLine("static readonly int[] Attempts = { " + string.Join(", ", table) + " };");
            return sb.ToString();
        }

        static string Verify()
        {
            var sb = new StringBuilder();
            for (int lv = 0; lv < LevelDef.Count; lv++)
            {
                var def = LevelDef.Get(lv);
                var any = LevelVerifier.Verify(def, false);
                var one = LevelVerifier.Verify(def, true);
                sb.AppendLine(LevelVerifier.Describe(def, any, one));
            }
            return sb.ToString();
        }
    }
}
