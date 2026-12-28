using System.Collections.Generic;
using System.ComponentModel;
using BitLocker.Lib;
using Drive = BitLocker.Lib.DriveDetails;

namespace Bitlocker
{
	/// <summary>
	/// The header of a column in the drive list, with its sort and filter state.
	/// </summary>
	public class DriveColumn : INotifyPropertyChanged
	{
		private ListSortDirection? _sort;

		public event PropertyChangedEventHandler PropertyChanged;

		public string Title { get; set; }

		/// <summary>The Drive property that holds the column's text.</summary>
		public string TextProperty { get; set; }

		/// <summary>The Drive property to sort by.</summary>
		public string SortProperty { get; set; }

		/// <summary>The direction the list is sorted in, or null if it is sorted by another column.</summary>
		public ListSortDirection? Sort
		{
			get => _sort;
			set
			{
				_sort = value;
				Changed(nameof(HeaderText));
			}
		}

		public string HeaderText => Title + (Sort == null ? "" : Sort == ListSortDirection.Ascending ? " \u25B2" : " \u25BC");

		public string FilterName => Strings.Get("FilterColumn", Title);

		/// <summary>The values to show. Empty means there is no filter.</summary>
		public HashSet<string> Allowed { get; } = new HashSet<string>();

		public bool IsFiltered => Allowed.Count > 0;

		public void FilterChanged() => Changed(nameof(IsFiltered));

		public string GetText(Drive drive) => (string)typeof(Drive).GetProperty(TextProperty).GetValue(drive) ?? "";

		public object GetSortValue(Drive drive) => typeof(Drive).GetProperty(SortProperty).GetValue(drive);

		public bool Accepts(Drive drive) => !IsFiltered || Allowed.Contains(GetText(drive));

		private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
	}
}
