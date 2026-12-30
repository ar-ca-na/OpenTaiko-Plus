using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace TJAPlayer3
{
    /// <summary>
    /// 「コ」（SENotes.png の上から 3 番目）を流す音符を、tja を書き換えずに指定するためのファイル（曲名.senotes.txt）。
    ///
    /// 演奏で tja を読んだとき、同じフォルダに無ければ作る。中身は tja と同じ譜面（1111, など）を全難易度ぶん写したもの。
    /// 1 を k に変えた音符だけ「コ」になる。tja はほかのソフトでも使うので触らない。
    ///
    /// 小節の中身が tja と合わないとき（1121, を 11k1, にした、文字数が違うなど）は、その小節だけ指定なしとして扱う。
    /// tja の譜面が後から変わったときは、合う小節の k を引き継いで作り直す。譜面が変わっていない間は絶対に書き換えない
    /// （書きかけや書き間違いを消さないため）。
    /// </summary>
    internal static class CSENotes指定
    {
        /// <summary>1 つの譜面（#START から #END まで）。</summary>
        internal sealed class C譜面
        {
            public string str難易度;
            /// <summary>STYLE: の値。無ければ空。</summary>
            public string strSTYLE = "";
            /// <summary>#START の後ろ（P1 / P2）。無ければ空。</summary>
            public string strSTART = "";
            /// <summary>命令行と音符の行（コメントとヘッダは除いたもの）。</summary>
            public string[] str行 = new string[0];
            /// <summary>同じ難易度・STYLE・#START が何個もあるときの、何個目か。</summary>
            public int n何個目;

            public string strキー => (str難易度 + "|" + strSTYLE + "|" + strSTART + "|" + n何個目).ToUpperInvariant();
        }

        private const string 拡張子 = ".senotes.txt";
        private const string 目印 = "// 譜面の印: ";

        /// <summary>
        /// 指定ファイルを読み（無ければ作り）、演奏する譜面の「コ」の位置を返す。[小節][文字の位置]。指定が無ければ null。
        /// </summary>
        /// <param name="l全譜面">tja に入っている全部の譜面</param>
        /// <param name="演奏する譜面">そのうち、いま演奏するもの</param>
        public static bool[][] t読む(string strTJA, List<C譜面> l全譜面, C譜面 演奏する譜面)
        {
            if (演奏する譜面 == null || l全譜面.Count == 0) return null;
            string path = strTJA.Substring(0, strTJA.Length - Path.GetExtension(strTJA).Length) + 拡張子;
            string 印 = t印を作る(l全譜面);

            if (!File.Exists(path))
            {
                File.WriteAllText(path, t文章を作る(strTJA, l全譜面, null, 印), new UTF8Encoding(true));
                Trace.TraceInformation("「コ」の指定ファイルを作りました。({0})", path);
                return null;
            }

            var 指定 = t解析する(File.ReadAllText(path, Encoding.UTF8), out string 前の印);
            if (前の印 != 印)
                t作り直す(path, strTJA, l全譜面, 指定, 印);

            if (!指定.TryGetValue(演奏する譜面.strキー, out var l指定)) return null;
            var l小節 = t小節に分ける(演奏する譜面.str行);
            var コ = t重ねる(l指定, l小節, false);

            int n個数 = コ.Sum(m => m.Count(b => b));
            var 合わない = Enumerable.Range(0, Math.Min(l指定.Count, l小節.Count))
                .Where(i => l指定[i].IndexOf('K') >= 0 && !t合うか(l指定[i], l小節[i])).Select(i => i + 1).ToList();
            Trace.TraceInformation("「コ」の指定: {0} 個 ({1}){2}", n個数, Path.GetFileName(path),
                合わない.Count == 0 ? "" : " / tja と合わないので普段どおりにした小節: " + string.Join(", ", 合わない));
            return n個数 > 0 ? コ : null;
        }

        /// <summary>音符の行を小節に分ける。1 行につき最初の「,」まで（本体の読み方と同じ）。</summary>
        public static List<string> t小節に分ける(string[] str行)
        {
            var l = new List<string>();
            var sb = new StringBuilder();
            foreach (string s in str行)
            {
                if (string.IsNullOrEmpty(s) || s[0] == '#') continue;
                int n = s.IndexOf(',');
                sb.Append(n < 0 ? s : s.Substring(0, n));
                if (n < 0) continue;
                l.Add(t整える(sb.ToString()));
                sb.Clear();
            }
            if (sb.Length > 0) l.Add(t整える(sb.ToString()));
            return l;
        }

        private static string t整える(string s)
        {
            return s.Length == 0 ? "0" : s.ToUpperInvariant();
        }

        private static bool t合うか(string str指定, string str小節)
        {
            if (str指定.Length != str小節.Length) return false;
            for (int i = 0; i < str指定.Length; i++)
                if (str指定[i] != str小節[i] && !(str指定[i] == 'K' && str小節[i] == '1')) return false;
            return true;
        }

        /// <summary>指定（k 入り）を tja の小節に重ね、「コ」の位置を返す。合わない小節は指定なしになる。</summary>
        /// <param name="b直した小節も">true なら、tja で直された小節も、同じ場所が 1 のままなら k を引き継ぐ（作り直し用）。</param>
        private static bool[][] t重ねる(List<string> l指定, List<string> l小節, bool b直した小節も)
        {
            var コ = l小節.Select(s => new bool[s.Length]).ToArray();
            int[] 相手 = t対応を取る(l指定, l小節, b直した小節も);
            for (int i = 0; i < l小節.Count; i++)
            {
                if (相手[i] < 0) continue;
                string f = l指定[相手[i]], t = l小節[i];
                if (f.Length != t.Length || (!b直した小節も && !t合うか(f, t))) continue;
                for (int j = 0; j < t.Length; j++)
                    コ[i][j] = f[j] == 'K' && t[j] == '1';
            }
            return コ;
        }

        /// <summary>
        /// tja の各小節が、指定ファイルの何番目の小節にあたるか（無ければ -1）。
        /// 小節の数が同じで tja も変わっていなければ順番どおり。違うときは、合う小節が一番多くなるように並べる（増えた・減った小節の後ろがずれない）。
        /// </summary>
        private static int[] t対応を取る(List<string> f, List<string> t, bool b直した小節も)
        {
            int nf = f.Count, nt = t.Count;
            var 相手 = Enumerable.Range(0, nt).Select(i => i < nf ? i : -1).ToArray();
            if ((nf == nt && !b直した小節も) || (long)nf * nt > 4000000) return 相手;

            // 合う小節の数（1 つ 10000 点）が一番多い並べ方。同じ数なら、続けて合うほう（+1 点）を選ぶ
            // （同じ中身の小節が前に増えたとき、k が増えたほうへ移ってしまわないように）。
            // d[i, j, 1] は、直前の小節どうしも合っているときの、ここから後ろの点。
            var d = new int[nf + 1, nt + 1, 2];
            for (int i = nf - 1; i >= 0; i--)
                for (int j = nt - 1; j >= 0; j--)
                {
                    int 飛ばす = Math.Max(d[i + 1, j, 0], d[i, j + 1, 0]);
                    int 合わせる = t合うか(f[i], t[j]) ? d[i + 1, j + 1, 1] + 10000 : -1;
                    d[i, j, 0] = Math.Max(飛ばす, 合わせる);
                    d[i, j, 1] = Math.Max(飛ばす, 合わせる + 1);
                }

            for (int j = 0; j < nt; j++) 相手[j] = -1;
            int a = 0, b = 0, a0 = 0, b0 = 0, 続き = 0;
            while (true)
            {
                bool b合う = a < nf && b < nt && t合うか(f[a], t[b])
                    && d[a + 1, b + 1, 1] + 10000 + 続き >= Math.Max(d[a + 1, b, 0], d[a, b + 1, 0]);
                if (b合う || a >= nf || b >= nt)
                {
                    if (!b合う) { a = nf; b = nt; }
                    // 合う小節に挟まれた区間は、小節の数が同じなら「中身が直された小節」とみなして順番に当てる。
                    if (a - a0 == b - b0)
                        for (int k = 0; k < b - b0; k++) 相手[b0 + k] = a0 + k;
                    if (!b合う) break;
                    相手[b++] = a++;
                    a0 = a; b0 = b; 続き = 1;
                }
                else
                {
                    if (d[a + 1, b, 0] >= d[a, b + 1, 0]) a++; else b++;
                    続き = 0;
                }
            }
            return 相手;
        }

        private static void t作り直す(string path, string strTJA, List<C譜面> l全譜面, Dictionary<string, List<string>> 指定, string 印)
        {
            int n前 = 指定.Values.Sum(l => l.Sum(s => s.Count(c => c == 'K')));
            int n後 = 0;
            var 新しい = new Dictionary<string, List<string>>();
            foreach (var 譜面 in l全譜面)
            {
                var l小節 = t小節に分ける(譜面.str行);
                if (指定.TryGetValue(譜面.strキー, out var l前))
                {
                    var コ = t重ねる(l前, l小節, true);
                    for (int i = 0; i < l小節.Count; i++)
                    {
                        var c = l小節[i].ToCharArray();
                        for (int j = 0; j < c.Length; j++)
                            if (コ[i][j]) { c[j] = 'K'; n後++; }
                        l小節[i] = new string(c);
                    }
                }
                新しい[譜面.strキー] = l小節;
            }

            // 引き継げない k があるときだけ、前のファイルを残す。
            if (n後 < n前)
            {
                string 控え = path.Substring(0, path.Length - 4) + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt";
                File.Copy(path, 控え, true);
                Trace.TraceWarning("「コ」の指定のうち {0} 個は、tja の譜面が変わったので引き継げませんでした。前のファイル: {1}", n前 - n後, 控え);
            }
            File.WriteAllText(path, t文章を作る(strTJA, l全譜面, 新しい, 印), new UTF8Encoding(true));
            Trace.TraceInformation("tja の譜面が変わったので、「コ」の指定ファイルを作り直しました。（k は {0} 個中 {1} 個を引き継ぎ）", n前, n後);

            指定.Clear();
            foreach (var kv in 新しい) 指定[kv.Key] = kv.Value;
        }

        private static string t印を作る(List<C譜面> l全譜面)
        {
            var sb = new StringBuilder();
            foreach (var 譜面 in l全譜面)
                sb.Append(譜面.strキー).Append('\n').Append(string.Join(",", t小節に分ける(譜面.str行))).Append('\n');
            using (var md5 = MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).Replace("-", "").ToLowerInvariant();
        }

        private static string t文章を作る(string strTJA, List<C譜面> l全譜面, Dictionary<string, List<string>> k入り, string 印)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// " + Path.GetFileName(strTJA) + " の「コ」の指定（OpenTaiko Plus が tja から自動で作ったファイル）");
            sb.AppendLine("//");
            sb.AppendLine("// 「コ」を流したい音符の 1 を k に変えて保存する。  例: 1111, → 11k1,");
            sb.AppendLine("// 次に演奏するとき（作譜支援なら F5 でも）から効く。元に戻すときは k を 1 に戻す。");
            sb.AppendLine("// 変えてよいのは 1 → k だけ。中身が tja と合わない小節は、その小節だけ普段どおりに流れる。");
            sb.AppendLine("// tja の譜面を直すと、k を引き継いで自動で作り直す。下の「譜面の印」の行は消さない。");
            sb.AppendLine(目印 + 印);

            string str前の難易度 = null;
            foreach (var 譜面 in l全譜面)
            {
                var l小節 = k入り != null ? k入り[譜面.strキー] : t小節に分ける(譜面.str行);
                sb.AppendLine();
                if (譜面.str難易度 != str前の難易度) sb.AppendLine("COURSE:" + 譜面.str難易度);
                str前の難易度 = 譜面.str難易度;
                if (譜面.strSTYLE != "") sb.AppendLine("STYLE:" + 譜面.strSTYLE);
                sb.AppendLine("#START" + (譜面.strSTART == "" ? "" : " " + 譜面.strSTART));

                bool b分岐あり = 譜面.str行.Any(s => s.StartsWith("#BRANCHSTART", StringComparison.OrdinalIgnoreCase));
                int n = 0;
                foreach (string s in 譜面.str行)
                {
                    if (string.IsNullOrEmpty(s)) continue;
                    if (s[0] == '#')
                    {
                        string u = s.ToUpperInvariant();
                        if (u.StartsWith("#BRANCH") || u == "#N" || u == "#E" || u == "#M") sb.AppendLine(s);
                        else if (u.StartsWith("#NEXTSONG")) sb.AppendLine("// " + s);
                        continue;
                    }
                    if (s.IndexOf(',') < 0) continue;
                    t小節を書く(sb, l小節, n++, b分岐あり, ",");
                }
                if (n < l小節.Count) t小節を書く(sb, l小節, n, b分岐あり, "");
                sb.AppendLine("#END");
            }
            return sb.ToString();
        }

        private static void t小節を書く(StringBuilder sb, List<string> l小節, int n, bool b分岐あり, string str終わり)
        {
            // 分岐があると画面の小節番号と行の順番が合わないので、目安は書かない。
            if (n % 10 == 0 && !b分岐あり) sb.AppendLine("// " + (n + 1) + " 小節目から");
            sb.AppendLine(l小節[n].Replace('K', 'k') + str終わり);
        }

        private static Dictionary<string, List<string>> t解析する(string str, out string 印)
        {
            印 = null;
            var r = new Dictionary<string, List<string>>();
            string str難易度 = "", strSTYLE = "";
            C譜面 今 = null;
            var l行 = new List<string>();
            var 終わった譜面 = new List<C譜面>();

            foreach (string 生 in str.Replace("\r", "\n").Split('\n'))
            {
                string s = 生.Trim();
                if (s.StartsWith(目印)) { 印 = s.Substring(目印.Length).Trim(); continue; }
                int c = s.IndexOf("//");
                if (c >= 0) s = s.Substring(0, c);
                // 全角で打った k や , も受ける
                s = s.Normalize(NormalizationForm.FormKC).Replace(" ", "");
                if (s == "") continue;
                string u = s.ToUpperInvariant();

                if (u.StartsWith("COURSE:")) { str難易度 = u.Substring(7); strSTYLE = ""; }
                else if (u.StartsWith("STYLE:")) strSTYLE = u.Substring(6);
                else if (u.StartsWith("#START"))
                {
                    今 = new C譜面 { str難易度 = str難易度, strSTYLE = strSTYLE, strSTART = u.Substring(6) };
                    l行.Clear();
                }
                else if (u == "#END")
                {
                    if (今 == null) continue;
                    // 1 行に何小節も書いてあっても読めるように、「,」ごとに分ける。
                    var l小節 = string.Join("", l行).Split(',').ToList();
                    if (l小節[l小節.Count - 1] == "") l小節.RemoveAt(l小節.Count - 1);
                    終わった譜面.Add(今);
                    t何個目かを付ける(終わった譜面);
                    r[今.strキー] = l小節.Select(t整える).ToList();
                    今 = null;
                }
                else if (u[0] != '#' && 今 != null) l行.Add(u);
            }
            return r;
        }

        /// <summary>同じ難易度・STYLE・#START の譜面に、出てくる順の番号を付ける。</summary>
        public static void t何個目かを付ける(List<C譜面> l)
        {
            var 数 = new Dictionary<string, int>();
            foreach (var 譜面 in l)
            {
                譜面.n何個目 = 0;
                string k = 譜面.strキー;
                数.TryGetValue(k, out int n);
                譜面.n何個目 = n;
                数[k] = n + 1;
            }
        }
    }
}
