using System;
using System.Globalization;
using System.Windows.Markup;
using BitLocker.Lib;

namespace Bitlocker
{
	/// <summary>
	/// Puts text in the user's language into a window's XAML, as {local:Text Key}.
	/// </summary>
	public class TextExtension : MarkupExtension
	{
		public TextExtension(string key)
		{
			Key = key;
		}

		[ConstructorArgument("key")]
		public string Key { get; set; }

		public override object ProvideValue(IServiceProvider serviceProvider) => Strings.Get(Key);
	}

	/// <summary>
	/// The language for a window. It picks the right fonts, as Japanese and Chinese draw some characters differently.
	/// </summary>
	public class TextLanguageExtension : MarkupExtension
	{
		public override object ProvideValue(IServiceProvider serviceProvider) => XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.Name);
	}
}
