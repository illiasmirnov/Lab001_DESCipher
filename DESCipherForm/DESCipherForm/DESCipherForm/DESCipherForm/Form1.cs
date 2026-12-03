
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DESCipherForm
{
    public partial class Form1 : Form
    {
        string result = "";

        public Form1()
        {
            InitializeComponent();

            label3.Text = "Очікування виконання...";

            button1.Click -= button1_Click;
            button2.Click -= button2_Click;
            label3.DoubleClick -= label3_DoubleClick;

            button1.Click += button1_Click;
            button2.Click += button2_Click;
            label3.DoubleClick += label3_DoubleClick;
        }

        private void button1_Click(object? sender, EventArgs e)
        {
            DesCipher();
        }

        private void button2_Click(object? sender, EventArgs e)
        {
            SelectFile();
        }

        private void label3_DoubleClick(object? sender, EventArgs e)
        {
            if (result.Length != 0)
            {
                Clipboard.SetText(result);

                MessageBox.Show("Результат скопійовано.");
            }
        }

        async void DesCipher()
        {
            string text = textBox1.Text;
            string key = textBox2.Text;

            result = "";

            label3.Text = "Очікування виконання...";

            if (string.IsNullOrEmpty(text))
            {
                MessageBox.Show("Введіть текст або оберіть файл.");
                return;
            }

            if (string.IsNullOrEmpty(key))
            {
                MessageBox.Show("Введіть ключ шифрування.");
                return;
            }

            if (checkBox1.Checked == checkBox2.Checked)
            {
                MessageBox.Show("Виберіть лише один режим роботи.");
                return;
            }

            button1.Enabled = false;
            button2.Enabled = false;

            try
            {
                byte[] keyBytes = ReadKey(key);

                if (DESCipher.IsWeakKey(keyBytes) == true)
                {
                    MessageBox.Show(
                        "Виявлено слабкий або напівслабкий ключ."
                    );

                    label3.Text = "Некоректний ключ.";

                    return;
                }

                if (checkBox1.Checked == true)
                {
                    result = DESCipher.Encrypt(text, keyBytes);
                }

                else if (checkBox2.Checked == true)
                {
                    result = DESCipher.Decrypt(text, keyBytes);
                }

                label3.Text = "";

                if (result.Length <= 200)
                {
                    for (int i = 0; i < result.Length; i++)
                    {
                        label3.Text += result[i];

                        await Task.Delay(10);
                    }
                }

                else
                {
                    label3.Text = result;
                }
            }

            catch (Exception ex)
            {
                result = "";

                MessageBox.Show(ex.Message);

                label3.Text = "Помилка виконання.";
            }

            finally
            {
                button1.Enabled = true;
                button2.Enabled = true;
            }
        }

        void SelectFile()
        {
            using (OpenFileDialog openFile = new OpenFileDialog())
            {
                openFile.Title = "Оберіть текстовий файл";

                openFile.Filter =
                    "Текстові файли (*.txt)|*.txt";

                openFile.CheckFileExists = true;

                if (openFile.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        textBox1.Text =
                            File.ReadAllText(openFile.FileName);

                        result = "";

                        label3.Text =
                            "Файл успішно завантажено.";
                    }

                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message);

                        label3.Text =
                            "Помилка завантаження файлу.";
                    }
                }
            }
        }

        static byte[] ReadKey(string key)
        {
            if (key.StartsWith(
                "0x", StringComparison.OrdinalIgnoreCase))
            {
                if (key.Length != 18)
                {
                    throw new Exception(
                        "HEX-ключ: 16 цифр після 0x."
                    );
                }

                return Convert.FromHexString(
                    key.Substring(2)
                );
            }

            if (key.Length != 8)
            {
                throw new Exception(
                    "Ключ: 8 символів ASCII або 0x + 16 HEX-цифр."
                );
            }

            for (int i = 0; i < key.Length; i++)
            {
                if (key[i] > 127)
                {
                    throw new Exception(
                        "Ключ має містити лише символи ASCII."
                    );
                }
            }

            return Encoding.ASCII.GetBytes(key);
        }
    }

    public static class DESCipher
    {
        public static string Encrypt(string text, byte[] key)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);

            int padding = 8 - data.Length % 8;

            byte[] padded = new byte[data.Length + padding];

            Array.Copy(data, padded, data.Length);

            for (int i = data.Length; i < padded.Length; i++)
            {
                padded[i] = (byte)padding;
            }

            return Convert.ToBase64String(
                ProcessData(padded, key, false)
            );
        }

        public static string Decrypt(string text, byte[] key)
        {
            byte[] data = Convert.FromBase64String(text);

            if (data.Length == 0 || data.Length % 8 != 0)
            {
                throw new Exception(
                    "Некоректна довжина шифротексту."
                );
            }

            byte[] result = ProcessData(data, key, true);

            int padding = result[result.Length - 1];

            if (padding < 1 || padding > 8)
            {
                throw new Exception(
                    "Некоректний ключ або шифротекст."
                );
            }

            for (int i = result.Length - padding;
                 i < result.Length; i++)
            {
                if (result[i] != padding)
                {
                    throw new Exception(
                        "Некоректний ключ або шифротекст."
                    );
                }
            }

            return new UTF8Encoding(false, true).GetString(
                result, 0, result.Length - padding
            );
        }

        static byte[] ProcessData(
            byte[] data, byte[] key, bool decrypt)
        {
            int[][] keys = GenerateRoundKeys(key);

            byte[] result = new byte[data.Length];

            for (int i = 0; i < data.Length; i += 8)
            {
                byte[] block = new byte[8];

                Array.Copy(data, i, block, 0, 8);

                Array.Copy(
                    ProcessBlock(block, keys, decrypt),
                    0, result, i, 8
                );
            }

            return result;
        }

        static byte[] ProcessBlock(
            byte[] block, int[][] keys, bool decrypt)
        {
            int[] bits = Permute(BytesToBits(block), IP);

            int[] left = new int[32];
            int[] right = new int[32];

            Array.Copy(bits, 0, left, 0, 32);
            Array.Copy(bits, 32, right, 0, 32);

            for (int i = 0; i < 16; i++)
            {
                int index = decrypt ? 15 - i : i;

                int[] oldRight = right;

                right = XOR(
                    left, Feistel(right, keys[index])
                );

                left = oldRight;
            }

            int[] combined = new int[64];

            Array.Copy(right, 0, combined, 0, 32);
            Array.Copy(left, 0, combined, 32, 32);

            return BitsToBytes(
                Permute(combined, FP)
            );
        }

        static int[] Feistel(int[] right, int[] key)
        {
            int[] mixed = XOR(
                Permute(right, E), key
            );

            int[] result = new int[32];

            for (int i = 0; i < 8; i++)
            {
                int p = i * 6;

                int row =
                    mixed[p] * 2 +
                    mixed[p + 5];

                int col =
                    mixed[p + 1] * 8 +
                    mixed[p + 2] * 4 +
                    mixed[p + 3] * 2 +
                    mixed[p + 4];

                int value = SBoxes[i, row, col];

                for (int j = 0; j < 4; j++)
                {
                    result[i * 4 + j] =
                        (value >> (3 - j)) & 1;
                }
            }

            return Permute(result, P);
        }

        static int[][] GenerateRoundKeys(byte[] key)
        {
            int[] bits = Permute(
                BytesToBits(key), PC1
            );

            int[] left = new int[28];
            int[] right = new int[28];

            Array.Copy(bits, 0, left, 0, 28);
            Array.Copy(bits, 28, right, 0, 28);

            int[][] keys = new int[16][];

            for (int i = 0; i < 16; i++)
            {
                left = LeftShift(left, Shifts[i]);

                right = LeftShift(right, Shifts[i]);

                int[] combined = new int[56];

                Array.Copy(left, 0, combined, 0, 28);
                Array.Copy(right, 0, combined, 28, 28);

                keys[i] = Permute(combined, PC2);
            }

            return keys;
        }

        public static bool IsWeakKey(byte[] key)
        {
            int[][] keys = GenerateRoundKeys(key);

            int count = 0;

            for (int i = 0; i < keys.Length; i++)
            {
                bool exists = false;

                for (int j = 0; j < i; j++)
                {
                    bool equal = true;

                    for (int k = 0; k < 48; k++)
                    {
                        if (keys[i][k] != keys[j][k])
                        {
                            equal = false;
                            break;
                        }
                    }

                    if (equal == true)
                    {
                        exists = true;
                        break;
                    }
                }

                if (exists == false)
                {
                    count++;
                }
            }

            return count <= 2;
        }

        static int[] Permute(int[] bits, int[] table)
        {
            int[] result = new int[table.Length];

            for (int i = 0; i < table.Length; i++)
            {
                result[i] = bits[table[i] - 1];
            }

            return result;
        }

        static int[] LeftShift(int[] bits, int count)
        {
            int[] result = new int[bits.Length];

            for (int i = 0; i < bits.Length; i++)
            {
                result[i] = bits[
                    (i + count) % bits.Length
                ];
            }

            return result;
        }

        static int[] XOR(int[] a, int[] b)
        {
            int[] result = new int[a.Length];

            for (int i = 0; i < a.Length; i++)
            {
                result[i] = a[i] ^ b[i];
            }

            return result;
        }

        static int[] BytesToBits(byte[] bytes)
        {
            int[] result = new int[bytes.Length * 8];

            for (int i = 0; i < bytes.Length; i++)
            {
                for (int j = 0; j < 8; j++)
                {
                    result[i * 8 + j] =
                        (bytes[i] >> (7 - j)) & 1;
                }
            }

            return result;
        }

        static byte[] BitsToBytes(int[] bits)
        {
            byte[] result = new byte[bits.Length / 8];

            for (int i = 0; i < result.Length; i++)
            {
                for (int j = 0; j < 8; j++)
                {
                    result[i] = (byte)(
                        (result[i] << 1) |
                        bits[i * 8 + j]
                    );
                }
            }

            return result;
        }

        static readonly int[] IP =
        {
            58,50,42,34,26,18,10,2,
            60,52,44,36,28,20,12,4,
            62,54,46,38,30,22,14,6,
            64,56,48,40,32,24,16,8,
            57,49,41,33,25,17,9,1,
            59,51,43,35,27,19,11,3,
            61,53,45,37,29,21,13,5,
            63,55,47,39,31,23,15,7
        };

        static readonly int[] E =
        {
            32,1,2,3,4,5,
            4,5,6,7,8,9,
            8,9,10,11,12,13,
            12,13,14,15,16,17,
            16,17,18,19,20,21,
            20,21,22,23,24,25,
            24,25,26,27,28,29,
            28,29,30,31,32,1
        };

        static readonly int[] P =
        {
            16,7,20,21,
            29,12,28,17,
            1,15,23,26,
            5,18,31,10,
            2,8,24,14,
            32,27,3,9,
            19,13,30,6,
            22,11,4,25
        };

        static readonly int[] PC1 =
        {
            57,49,41,33,25,17,9,
            1,58,50,42,34,26,18,
            10,2,59,51,43,35,27,
            19,11,3,60,52,44,36,
            63,55,47,39,31,23,15,
            7,62,54,46,38,30,22,
            14,6,61,53,45,37,29,
            21,13,5,28,20,12,4
        };

        static readonly int[] PC2 =
        {
            14,17,11,24,1,5,
            3,28,15,6,21,10,
            23,19,12,4,26,8,
            16,7,27,20,13,2,
            41,52,31,37,47,55,
            30,40,51,45,33,48,
            44,49,39,56,34,53,
            46,42,50,36,29,32
        };

        static readonly int[] Shifts =
        {
            1,1,2,2,
            2,2,2,2,
            1,2,2,2,
            2,2,2,1
        };

        static readonly int[] FP =
        {
            40,8,48,16,56,24,64,32,
            39,7,47,15,55,23,63,31,
            38,6,46,14,54,22,62,30,
            37,5,45,13,53,21,61,29,
            36,4,44,12,52,20,60,28,
            35,3,43,11,51,19,59,27,
            34,2,42,10,50,18,58,26,
            33,1,41,9,49,17,57,25
        };

        static readonly int[,,] SBoxes =
        {
            {
                {14,4,13,1,2,15,11,8,3,10,6,12,5,9,0,7},
                {0,15,7,4,14,2,13,1,10,6,12,11,9,5,3,8},
                {4,1,14,8,13,6,2,11,15,12,9,7,3,10,5,0},
                {15,12,8,2,4,9,1,7,5,11,3,14,10,0,6,13}
            },

            {
                {15,1,8,14,6,11,3,4,9,7,2,13,12,0,5,10},
                {3,13,4,7,15,2,8,14,12,0,1,10,6,9,11,5},
                {0,14,7,11,10,4,13,1,5,8,12,6,9,3,2,15},
                {13,8,10,1,3,15,4,2,11,6,7,12,0,5,14,9}
            },

            {
                {10,0,9,14,6,3,15,5,1,13,12,7,11,4,2,8},
                {13,7,0,9,3,4,6,10,2,8,5,14,12,11,15,1},
                {13,6,4,9,8,15,3,0,11,1,2,12,5,10,14,7},
                {1,10,13,0,6,9,8,7,4,15,14,3,11,5,2,12}
            },

            {
                {7,13,14,3,0,6,9,10,1,2,8,5,11,12,4,15},
                {13,8,11,5,6,15,0,3,4,7,2,12,1,10,14,9},
                {10,6,9,0,12,11,7,13,15,1,3,14,5,2,8,4},
                {3,15,0,6,10,1,13,8,9,4,5,11,12,7,2,14}
            },

            {
                {2,12,4,1,7,10,11,6,8,5,3,15,13,0,14,9},
                {14,11,2,12,4,7,13,1,5,0,15,10,3,9,8,6},
                {4,2,1,11,10,13,7,8,15,9,12,5,6,3,0,14},
                {11,8,12,7,1,14,2,13,6,15,0,9,10,4,5,3}
            },

            {
                {12,1,10,15,9,2,6,8,0,13,3,4,14,7,5,11},
                {10,15,4,2,7,12,9,5,6,1,13,14,0,11,3,8},
                {9,14,15,5,2,8,12,3,7,0,4,10,1,13,11,6},
                {4,3,2,12,9,5,15,10,11,14,1,7,6,0,8,13}
            },

            {
                {4,11,2,14,15,0,8,13,3,12,9,7,5,10,6,1},
                {13,0,11,7,4,9,1,10,14,3,5,12,2,15,8,6},
                {1,4,11,13,12,3,7,14,10,15,6,8,0,5,9,2},
                {6,11,13,8,1,4,10,7,9,5,0,15,14,2,3,12}
            },

            {
                {13,2,8,4,6,15,11,1,10,9,3,14,5,0,12,7},
                {1,15,13,8,10,3,7,4,12,5,6,11,0,14,9,2},
                {7,11,4,1,9,12,14,2,0,6,10,13,15,3,5,8},
                {2,1,14,7,4,10,8,13,15,12,9,0,3,5,6,11}
            }
        };
    }
}
