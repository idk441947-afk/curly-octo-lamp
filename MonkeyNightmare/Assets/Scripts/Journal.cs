using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Mines
{
    // Alternate two complete records. A short write or sudden power loss can
    // invalidate the record being written but never touches the previous slot.
    public sealed class Journal
    {
        const int Format = 1;
        readonly string folder;
        long serial;
        int current = -1;
        public bool Recovered { get; private set; }

        public Journal(string path) { folder = path; }
        string Slot(int i) => Path.Combine(folder, "lift-" + i + ".sav");
        static byte[] Hash(byte[] data)
        {
            using (var sha = SHA256.Create()) return sha.ComputeHash(data);
        }

        public Profile Load(Func<string, Profile> decode)
        {
            Profile best = null;
            current = -1;
            serial = 0;
            Recovered = false;
            for (int i = 0; i < 2; i++)
            {
                string path = Slot(i);
                if (!File.Exists(path)) continue;
                try
                {
                    using (var reader = new BinaryReader(File.OpenRead(path)))
                    {
                        long size = reader.BaseStream.Length;
                        if (size <= 44 || size > 65536) throw new InvalidDataException();
                        byte[] data = reader.ReadBytes((int)size - 32);
                        foreach (byte b in Hash(data))
                            if (b != reader.ReadByte()) throw new InvalidDataException();
                        if (BitConverter.ToInt32(data, 0) != Format) throw new InvalidDataException();
                        long n = BitConverter.ToInt64(data, 4);
                        if (n <= 0 || n == long.MaxValue) throw new InvalidDataException();
                        var p = decode(Encoding.UTF8.GetString(data, 12, data.Length - 12));
                        if (p == null || !p.Valid() || p.unlimited) throw new InvalidDataException();
                        if (n <= serial) continue;
                        current = i;
                        best = p;
                        serial = n;
                    }
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException ||
                    e is ArgumentException || e is UnauthorizedAccessException || e is FormatException)
                {
                    Recovered = true;
                }
            }
            return best ?? new Profile();
        }

        public void Save(Profile profile, Func<Profile, string> encode)
        {
            if (profile.unlimited || !profile.Valid()) throw new InvalidDataException("Profile cannot be saved");
            byte[] text = Encoding.UTF8.GetBytes(encode(profile));
            byte[] data = new byte[text.Length + 12];
            Buffer.BlockCopy(BitConverter.GetBytes(Format), 0, data, 0, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(serial + 1), 0, data, 4, 8);
            Buffer.BlockCopy(text, 0, data, 12, text.Length);
            int next = current == 0 ? 1 : 0;
            Directory.CreateDirectory(folder);
            using (var file = new FileStream(Slot(next), FileMode.Create, FileAccess.Write, FileShare.None))
            {
                file.Write(data, 0, data.Length);
                file.Write(Hash(data), 0, 32);
                file.Flush(true);
            }
            ++serial;
            current = next;
        }
    }
}
