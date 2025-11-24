// Program.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Matmaluongtu
{
    class Program
    {
        static Random rng = new Random();

        static int RandBit() => rng.Next(0, 2); // 0 or 1
        static char RandBasis() => rng.Next(0, 2) == 0 ? '+' : 'x';
        static bool Chance(double p) => rng.NextDouble() < p;

        static void Main(string[] args)
        {
            Console.WriteLine("BB84 Simulator (C#) - Console");
            // --- Nhập tham số (có thể gõ trực tiếp)
            int N = ReadInt("Nhap so luong bit N (vd:100): ", 1, 1000000, 200);
            double pEve = ReadDouble("Nhap ti le Eve can thiep p (0..1) (vd:0.0): ", 0.0, 1.0, 0.0);
            int sampleK = ReadInt("Nhap so bit de sample-check (vd:10): ", 0, 1000000, 10);
            double threshold = ReadDouble("Nhap nganh BER threshold (0..1) (vd:0.15): ", 0.0, 1.0, 0.15);
            Console.Write("Muon luu khoa vao file? (nhap ten file hoac enter de bo qua): ");
            string outFile = Console.ReadLine()?.Trim();

            // 1) Alice prepare
            var aliceBits = new int[N];
            var aliceBases = new char[N];
            for (int i = 0; i < N; ++i)
            {
                aliceBits[i] = RandBit();
                aliceBases[i] = RandBasis();
            }

            // 2) Bob measure (channel includes optional Eve intercept-resend)
            var bobBases = new char[N];
            var bobResults = new int[N];
            for (int i = 0; i < N; ++i)
            {
                bobBases[i] = RandBasis();

                if (Chance(pEve)) // Eve intercept-resend
                {
                    char eveBasis = RandBasis();
                    int eveResult = (eveBasis == aliceBases[i]) ? aliceBits[i] : RandBit();
                    // Eve resends according to eveBasis/eveResult; Bob measures:
                    bobResults[i] = (bobBases[i] == eveBasis) ? eveResult : RandBit();
                }
                else
                {
                    // No Eve
                    bobResults[i] = (bobBases[i] == aliceBases[i]) ? aliceBits[i] : RandBit();
                }
            }

            // 3) Public discussion: keep only positions where bases match
            var matchedPositions = new List<int>();
            var keyAlice = new List<int>();
            var keyBob = new List<int>();
            for (int i = 0; i < N; ++i)
            {
                if (aliceBases[i] == bobBases[i])
                {
                    matchedPositions.Add(i);
                    keyAlice.Add(aliceBits[i]);
                    keyBob.Add(bobResults[i]);
                }
            }

            // 4) Sample-check
            List<int> finalAlice = null;
            List<int> finalBob = null;
            double berSample = 0.0;
            bool insecure = false;
            string sampleInfo = "no-sample";

            if (matchedPositions.Count == 0)
            {
                Console.WriteLine("\nKhong co matched bits -> khong co khoa.\n");
            }
            else if (sampleK > 0 && sampleK < matchedPositions.Count)
            {
                // pick sampleK random indices among matched bits
                var idxList = Enumerable.Range(0, matchedPositions.Count).ToList();
                Shuffle(idxList);
                var sampleIdxs = idxList.Take(sampleK).ToList();

                int mismatches = 0;
                Console.WriteLine("\n--- SAMPLE-CHECK (Revealed bits) ---");
                foreach (int idx in sampleIdxs)
                {
                    int pos = matchedPositions[idx];
                    Console.WriteLine($"pos={pos} : Alice={keyAlice[idx]} , Bob={keyBob[idx]}");
                    if (keyAlice[idx] != keyBob[idx]) mismatches++;
                }
                berSample = (double)mismatches / sampleK;
                insecure = berSample > threshold;
                sampleInfo = $"{mismatches}/{sampleK}";

                // Remove revealed bits from final key
                finalAlice = new List<int>();
                finalBob = new List<int>();
                for (int i = 0; i < keyAlice.Count; ++i)
                {
                    if (!sampleIdxs.Contains(i))
                    {
                        finalAlice.Add(keyAlice[i]);
                        finalBob.Add(keyBob[i]);
                    }
                }
            }
            else
            {
                // no sample or sampleK >= matched -> keep all
                finalAlice = new List<int>(keyAlice);
                finalBob = new List<int>(keyBob);
            }

            // 5) Summary
            Console.WriteLine("\n=== SIMULATION SUMMARY ===");
            Console.WriteLine($"Total bits sent: {N}");
            Console.WriteLine($"Matched positions count: {matchedPositions.Count}");
            Console.WriteLine($"Matched positions: {string.Join(", ", matchedPositions.Take(50))}" + (matchedPositions.Count > 50 ? ", ..." : ""));
            Console.WriteLine($"\nAlice kept key (len {keyAlice.Count}): {StringFromBits(keyAlice, 128)}");
            Console.WriteLine($"Bob   kept key (len {keyBob.Count}): {StringFromBits(keyBob, 128)}");

            if (finalAlice != null)
            {
                Console.WriteLine($"\nAfter sample-check final key length: {finalAlice.Count}");
                Console.WriteLine($"Final Alice (preview): {StringFromBits(finalAlice, 256)}");
                Console.WriteLine($"Final Bob   (preview): {StringFromBits(finalBob, 256)}");
            }

            Console.WriteLine($"\nSample info: {sampleInfo}");
            Console.WriteLine($"Estimated BER (sample): {berSample * 100.0:F3}%");
            Console.WriteLine($"Insecure (BER > {threshold * 100.0:F1}%)? {(insecure ? "YES" : "NO")}");

            // 6) Save file if asked
            if (!string.IsNullOrEmpty(outFile))
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(outFile) ?? ".");
                    File.WriteAllText(outFile, string.Concat(finalAlice.Select(b => (char)('0' + b))));
                    Console.WriteLine($"Saved final key (Alice side) to: {outFile}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Error saving key: " + ex.Message);
                }
            }

            Console.WriteLine("\nDone. Press Enter to exit.");
            Console.ReadLine();
        }

        static int ReadInt(string prompt, int min, int max, int defaultVal)
        {
            while (true)
            {
                Console.Write(prompt);
                var s = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(s))
                {
                    return defaultVal;
                }
                if (int.TryParse(s.Trim(), out int v) && v >= min && v <= max) return v;
                Console.WriteLine($"Nhap so nguyen tu {min} den {max} hoac Enter de dung {defaultVal}.");
            }
        }

        static double ReadDouble(string prompt, double min, double max, double defaultVal)
        {
            while (true)
            {
                Console.Write(prompt);
                var s = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(s)) return defaultVal;
                if (double.TryParse(s.Trim(), out double v) && v >= min && v <= max) return v;
                Console.WriteLine($"Nhap so thuc tu {min} den {max} hoac Enter de dung {defaultVal}.");
            }
        }

        static void Shuffle<T>(IList<T> list)
        {
            int n = list.Count;
            for (int i = n - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        static string StringFromBits(IList<int> bits, int maxPreview)
        {
            var s = string.Concat(bits.Select(b => (char)('0' + b)));
            if (s.Length <= maxPreview) return s;
            return s.Substring(0, maxPreview) + "...";
        }
    }
}
