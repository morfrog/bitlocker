using System;
using System.Security.Cryptography;

namespace BitLocker.Lib
{
	/// <summary>
	/// The scrypt password hash (RFC 7914), which Windows doesn't provide. Each guess needs 128 * r * n bytes of memory,
	/// which makes guessing on graphics cards or custom hardware far more expensive than with PBKDF2.
	/// </summary>
	internal static class Scrypt
	{
		/// <param name="n">Cost: a power of two.</param>
		/// <param name="r">Block size.</param>
		public static byte[] DeriveKey(byte[] secret, byte[] salt, int n, int r, int length)
		{
			if (n < 2 || (n & (n - 1)) != 0 || r < 1)
				throw new ArgumentOutOfRangeException(nameof(n));

			int words = 32 * r;
			byte[] bytes = null;
			uint[] block = new uint[words];
			uint[] scratch = new uint[words];
			// One array per entry, as a single array could need more contiguous memory than a 32-bit process has.
			uint[][] memory = new uint[n][];
			try
			{
				bytes = Pbkdf2(secret, salt, words * 4);
				for (int i = 0; i < n; i++)
					memory[i] = new uint[words];

				Buffer.BlockCopy(bytes, 0, block, 0, words * 4);
				Mix(ref block, ref scratch, memory, r);
				Buffer.BlockCopy(block, 0, bytes, 0, words * 4);

				return Pbkdf2(secret, bytes, length);
			}
			finally
			{
				if (bytes != null)
					Array.Clear(bytes, 0, bytes.Length);
				Array.Clear(block, 0, words);
				Array.Clear(scratch, 0, words);
				foreach (uint[] entry in memory)
				{
					if (entry != null)
						Array.Clear(entry, 0, words);
				}
			}
		}

		private static byte[] Pbkdf2(byte[] secret, byte[] salt, int length)
		{
			using (var pbkdf2 = new Rfc2898DeriveBytes(secret, salt, 1, HashAlgorithmName.SHA256))
				return pbkdf2.GetBytes(length);
		}

		/// <summary>scryptROMix: fills the memory, then reads it back in an order that depends on the contents.</summary>
		private static void Mix(ref uint[] x, ref uint[] y, uint[][] memory, int r)
		{
			int words = x.Length;
			uint[] swap;
			for (int i = 0; i < memory.Length; i++)
			{
				Buffer.BlockCopy(x, 0, memory[i], 0, words * 4);
				MixBlock(x, y, r);
				swap = x; x = y; y = swap;
			}
			for (int i = 0; i < memory.Length; i++)
			{
				uint[] entry = memory[x[words - 16] & (uint)(memory.Length - 1)];
				for (int k = 0; k < x.Length && k < entry.Length; k++)
					x[k] ^= entry[k];
				MixBlock(x, y, r);
				swap = x; x = y; y = swap;
			}
		}

		/// <summary>scryptBlockMix, using Salsa20/8.</summary>
		private static void MixBlock(uint[] input, uint[] output, int r)
		{
			int last = input.Length - 16;
			uint s0 = input[last], s1 = input[last + 1], s2 = input[last + 2], s3 = input[last + 3],
				s4 = input[last + 4], s5 = input[last + 5], s6 = input[last + 6], s7 = input[last + 7],
				s8 = input[last + 8], s9 = input[last + 9], s10 = input[last + 10], s11 = input[last + 11],
				s12 = input[last + 12], s13 = input[last + 13], s14 = input[last + 14], s15 = input[last + 15];

			for (int i = 0; i < 2 * r; i++)
			{
				int from = i * 16;
				uint x0 = s0 ^= input[from], x1 = s1 ^= input[from + 1], x2 = s2 ^= input[from + 2], x3 = s3 ^= input[from + 3],
					x4 = s4 ^= input[from + 4], x5 = s5 ^= input[from + 5], x6 = s6 ^= input[from + 6], x7 = s7 ^= input[from + 7],
					x8 = s8 ^= input[from + 8], x9 = s9 ^= input[from + 9], x10 = s10 ^= input[from + 10], x11 = s11 ^= input[from + 11],
					x12 = s12 ^= input[from + 12], x13 = s13 ^= input[from + 13], x14 = s14 ^= input[from + 14], x15 = s15 ^= input[from + 15];

				for (int round = 0; round < 8; round += 2)
				{
					uint t;
					t = x0 + x12; x4 ^= t << 7 | t >> 25; t = x4 + x0; x8 ^= t << 9 | t >> 23;
					t = x8 + x4; x12 ^= t << 13 | t >> 19; t = x12 + x8; x0 ^= t << 18 | t >> 14;
					t = x5 + x1; x9 ^= t << 7 | t >> 25; t = x9 + x5; x13 ^= t << 9 | t >> 23;
					t = x13 + x9; x1 ^= t << 13 | t >> 19; t = x1 + x13; x5 ^= t << 18 | t >> 14;
					t = x10 + x6; x14 ^= t << 7 | t >> 25; t = x14 + x10; x2 ^= t << 9 | t >> 23;
					t = x2 + x14; x6 ^= t << 13 | t >> 19; t = x6 + x2; x10 ^= t << 18 | t >> 14;
					t = x15 + x11; x3 ^= t << 7 | t >> 25; t = x3 + x15; x7 ^= t << 9 | t >> 23;
					t = x7 + x3; x11 ^= t << 13 | t >> 19; t = x11 + x7; x15 ^= t << 18 | t >> 14;

					t = x0 + x3; x1 ^= t << 7 | t >> 25; t = x1 + x0; x2 ^= t << 9 | t >> 23;
					t = x2 + x1; x3 ^= t << 13 | t >> 19; t = x3 + x2; x0 ^= t << 18 | t >> 14;
					t = x5 + x4; x6 ^= t << 7 | t >> 25; t = x6 + x5; x7 ^= t << 9 | t >> 23;
					t = x7 + x6; x4 ^= t << 13 | t >> 19; t = x4 + x7; x5 ^= t << 18 | t >> 14;
					t = x10 + x9; x11 ^= t << 7 | t >> 25; t = x11 + x10; x8 ^= t << 9 | t >> 23;
					t = x8 + x11; x9 ^= t << 13 | t >> 19; t = x9 + x8; x10 ^= t << 18 | t >> 14;
					t = x15 + x14; x12 ^= t << 7 | t >> 25; t = x12 + x15; x13 ^= t << 9 | t >> 23;
					t = x13 + x12; x14 ^= t << 13 | t >> 19; t = x14 + x13; x15 ^= t << 18 | t >> 14;
				}

				// Even blocks go in the first half of the output, and odd ones in the second.
				int to = ((i >> 1) + (i & 1) * r) * 16;
				output[to] = s0 += x0; output[to + 1] = s1 += x1; output[to + 2] = s2 += x2; output[to + 3] = s3 += x3;
				output[to + 4] = s4 += x4; output[to + 5] = s5 += x5; output[to + 6] = s6 += x6; output[to + 7] = s7 += x7;
				output[to + 8] = s8 += x8; output[to + 9] = s9 += x9; output[to + 10] = s10 += x10; output[to + 11] = s11 += x11;
				output[to + 12] = s12 += x12; output[to + 13] = s13 += x13; output[to + 14] = s14 += x14; output[to + 15] = s15 += x15;
			}
		}
	}
}
