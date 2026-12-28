using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace BitLocker.Lib
{
	internal enum Command
	{
		GetDrives,
		Unlock,
		Lock,
		SetPassword,
		DisableAutoUnlock,
		StopLockingAtStartup,
		RemoveAppPassword,
	}

	/// <summary>What the service sends first, for the app to answer in its request.</summary>
	[DataContract]
	internal class Hello
	{
		[DataMember]
		public byte[] Challenge { get; set; }
	}

	/// <summary>What the app sends to the service. Each connection carries one request and one response.</summary>
	[DataContract]
	internal class Request
	{
		/// <summary>The answer to the service's challenge.</summary>
		[DataMember]
		public byte[] Answer { get; set; }

		[DataMember]
		public Command Command { get; set; }

		[DataMember]
		public string DeviceID { get; set; }

		/// <summary>A password or recovery key.</summary>
		[DataMember]
		public string Secret { get; set; }

		/// <summary>The drive's current password or a recovery key, for changes that need one.</summary>
		[DataMember]
		public string Proof { get; set; }

		/// <summary>The language to answer in.</summary>
		[DataMember]
		public string Language { get; set; }

		/// <summary>The culture to write dates and numbers for.</summary>
		[DataMember]
		public string Formats { get; set; }
	}

	[DataContract]
	internal class Response
	{
		/// <summary>What went wrong, to show to the user, or null if it worked.</summary>
		[DataMember]
		public string Error { get; set; }

		[DataMember]
		public bool Result { get; set; }

		[DataMember]
		public List<DriveDetails> Drives { get; set; }
	}

	/// <summary>
	/// Sends messages over a pipe as their length, then XML. Only the types above can be read, whatever the other end sends.
	/// </summary>
	internal static class PipeMessage
	{
		public const string PipeName = "BitLockerManager";
		public const int MaxRequest = 16 * 1024;
		public const int MaxResponse = 1024 * 1024;

		public static async Task WriteAsync<T>(Stream stream, T message, CancellationToken cancel)
		{
			byte[] content;
			using (var memory = new MemoryStream())
			{
				new DataContractSerializer(typeof(T)).WriteObject(memory, message);
				content = memory.ToArray();
			}
			try
			{
				await stream.WriteAsync(BitConverter.GetBytes(content.Length), 0, 4, cancel).ConfigureAwait(false);
				await stream.WriteAsync(content, 0, content.Length, cancel).ConfigureAwait(false);
				await stream.FlushAsync(cancel).ConfigureAwait(false);
			}
			finally
			{
				Array.Clear(content, 0, content.Length); // It may hold a password.
			}
		}

		public static async Task<T> ReadAsync<T>(Stream stream, int maxLength, CancellationToken cancel)
		{
			int length = BitConverter.ToInt32(await ReadBytesAsync(stream, 4, cancel).ConfigureAwait(false), 0);
			if (length <= 0 || length > maxLength)
				throw new InvalidDataException("Unexpected message length.");

			byte[] content = await ReadBytesAsync(stream, length, cancel).ConfigureAwait(false);
			try
			{
				using (XmlDictionaryReader reader = XmlDictionaryReader.CreateTextReader(content, new XmlDictionaryReaderQuotas()))
					return (T)new DataContractSerializer(typeof(T)).ReadObject(reader);
			}
			catch (Exception ex) when (ex is SerializationException || ex is XmlException)
			{
				throw new InvalidDataException("Unexpected message.", ex);
			}
			finally
			{
				Array.Clear(content, 0, content.Length);
			}
		}

		private static async Task<byte[]> ReadBytesAsync(Stream stream, int count, CancellationToken cancel)
		{
			byte[] bytes = new byte[count];
			int done = 0;
			while (done < count)
			{
				int read = await stream.ReadAsync(bytes, done, count - done, cancel).ConfigureAwait(false);
				if (read == 0)
					throw new EndOfStreamException();
				done += read;
			}
			return bytes;
		}
	}
}
