using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Nindoryu.Core.Common
{
    /// <summary>
    /// 确定性 SHA-256 状态哈希构造器，用于存档完整性核对与同 Seed 复现验证。
    /// </summary>
    public sealed class DeterministicHasher : IDisposable
    {
        private readonly MemoryStream _buffer = new MemoryStream(4096);
        private readonly BinaryWriter _writer;

        public DeterministicHasher()
        {
            _writer = new BinaryWriter(_buffer, Encoding.UTF8, leaveOpen: true);
        }

        public void Write(string value)
        {
            if (value == null)
            {
                _writer.Write(-1);
                return;
            }

            byte[] bytes = Encoding.UTF8.GetBytes(value);
            _writer.Write(bytes.Length);
            _writer.Write(bytes);
        }

        public void Write(int value) => _writer.Write(value);
        public void Write(long value) => _writer.Write(value);
        public void Write(ulong value) => _writer.Write(value);
        public void Write(bool value) => _writer.Write(value);

        public void Write(double value)
        {
            Write(value.ToString("G17", CultureInfo.InvariantCulture));
        }

        public void Write(EntityId id)
        {
            _writer.Write((int)id.Kind);
            _writer.Write(id.Sequence);
        }

        public string ComputeHexHash()
        {
            _writer.Flush();
            byte[] data = _buffer.ToArray();
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }

                return sb.ToString();
            }
        }

        public void Dispose()
        {
            _writer.Dispose();
            _buffer.Dispose();
        }
    }
}
