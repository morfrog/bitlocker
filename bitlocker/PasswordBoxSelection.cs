using System.Linq;
using System.Reflection;
using System.Windows.Controls;

namespace Bitlocker
{
	/// <summary>
	/// Reads and sets the caret and selection of a PasswordBox. WPF has no public way to do this, and
	/// setting the password always moves the caret to the start.
	/// </summary>
	internal static class PasswordBoxSelection
	{
		private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

		public static void Get(PasswordBox box, out int start, out int length)
		{
			object selection = typeof(PasswordBox).GetProperty("Selection", Hidden).GetValue(box);
			start = GetOffset(selection, "Start");
			length = GetOffset(selection, "End") - start;
		}

		public static void Set(PasswordBox box, int start, int length)
		{
			typeof(PasswordBox).GetMethod("Select", Hidden).Invoke(box, new object[] { start, length });
		}

		private static int GetOffset(object selection, string edge)
		{
			object pointer = selection.GetType().GetInterfaces().First(i => i.Name == "ITextRange")
				.GetProperty(edge).GetValue(selection);
			return (int)pointer.GetType().GetProperty("Offset", Hidden).GetValue(pointer);
		}
	}
}
