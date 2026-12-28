using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Xml.Linq;

namespace BitLocker.Lib
{
	/// <summary>
	/// A scheduled task that runs the standalone app as administrator when its user signs in, without asking each time.
	/// </summary>
	/// <remarks>
	/// Only for an installed app. If other programs could replace the app's file, they could use this to take over the PC.
	/// </remarks>
	internal static class StartupTask
	{
		// Values from the Task Scheduler API.
		private const int TASK_ENUM_HIDDEN = 1;
		private const int TASK_VALIDATE_ONLY = 1;
		private const int TASK_CREATE_OR_UPDATE = 6;
		private const int TASK_LOGON_INTERACTIVE_TOKEN = 3;

		private const string NamePrefix = "BitLocker Manager - run at startup ";

		// Earlier versions used one task for each drive.
		private const string OldNamePrefix = "BitLocker drives - lock ";

		// Only administrators and Windows can see or change the task.
		private const string Permissions = "D:P(A;;FA;;;BA)(A;;FA;;;SY)";

		private static readonly XNamespace Namespace = "http://schemas.microsoft.com/windows/2004/02/mit/task";

		private static string CurrentUser
		{
			get
			{
				using (WindowsIdentity user = WindowsIdentity.GetCurrent())
					return user.User.Value;
			}
		}

		/// <summary>Returns the app's options, or null if the task is off.</summary>
		public static string GetArguments() => Try(() =>
		{
			foreach (dynamic task in GetTasks(NamePrefix + CurrentUser))
				return (bool)task.Enabled ? (string)XElement.Parse((string)task.Xml).Element(Namespace + "Actions")
					?.Element(Namespace + "Exec")?.Element(Namespace + "Arguments") ?? "" : null;
			return null;
		});

		public static void Set(string program, string arguments) => Try<object>(() => GetRootFolder().RegisterTask(NamePrefix + CurrentUser,
			Create(program, arguments), TASK_CREATE_OR_UPDATE, null, null, TASK_LOGON_INTERACTIVE_TOKEN, Permissions));

		public static void Remove() => RemoveAll(NamePrefix + CurrentUser);

		/// <summary>For the service, which replaces a standalone app: removes every user's task.</summary>
		public static void RemoveForAllUsers() => RemoveAll(NamePrefix);

		/// <summary>Makes sure drives chosen in an earlier version are still locked, and removes their tasks.</summary>
		public static void ReplaceOldTasks() => Try<object>(() =>
		{
			foreach (dynamic task in GetTasks(OldNamePrefix))
			{
				string name = task.Name;
				if (Guid.TryParseExact(name.Substring(OldNamePrefix.Length), "B", out Guid volume))
				{
					if ((bool)task.Enabled) // Otherwise the user had switched it off.
						StartupLock.Set($@"\\?\Volume{volume:B}\", true);
					GetRootFolder().DeleteTask(name, 0);
				}
			}
			return null;
		});

		/// <summary>Checks that Task Scheduler accepts the task, without creating it.</summary>
		internal static void Validate(string program, string arguments) => GetRootFolder().RegisterTask(NamePrefix + CurrentUser,
			Create(program, arguments), TASK_VALIDATE_ONLY, null, null, TASK_LOGON_INTERACTIVE_TOKEN, null);

		internal static string Create(string program, string arguments)
		{
			XNamespace ns = Namespace;
			return new XElement(ns + "Task",
				new XAttribute("version", "1.2"),
				new XElement(ns + "RegistrationInfo",
					new XElement(ns + "Description", "Runs BitLocker Manager when you sign in. Change this in its settings.")),
				new XElement(ns + "Triggers",
					new XElement(ns + "LogonTrigger", new XElement(ns + "UserId", CurrentUser))),
				new XElement(ns + "Principals",
					new XElement(ns + "Principal", new XAttribute("id", "Author"),
						new XElement(ns + "UserId", CurrentUser),
						new XElement(ns + "LogonType", "InteractiveToken"),
						new XElement(ns + "RunLevel", "HighestAvailable"))),
				new XElement(ns + "Settings",
					new XElement(ns + "MultipleInstancesPolicy", "IgnoreNew"),
					new XElement(ns + "DisallowStartIfOnBatteries", false),
					new XElement(ns + "StopIfGoingOnBatteries", false),
					new XElement(ns + "ExecutionTimeLimit", "PT0S"), // No limit
					new XElement(ns + "Priority", 4)),
				new XElement(ns + "Actions", new XAttribute("Context", "Author"),
					new XElement(ns + "Exec",
						new XElement(ns + "Command", $"\"{program}\""),
						new XElement(ns + "Arguments", arguments))))
				.ToString();
		}

		private static void RemoveAll(string prefix) => Try<object>(() =>
		{
			foreach (dynamic task in GetTasks(prefix))
				GetRootFolder().DeleteTask((string)task.Name, 0);
			return null;
		});

		private static List<dynamic> GetTasks(string prefix)
		{
			var tasks = new List<dynamic>();
			foreach (dynamic task in GetRootFolder().GetTasks(TASK_ENUM_HIDDEN))
			{
				if (((string)task.Name).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
					tasks.Add(task);
			}
			return tasks;
		}

		private static dynamic GetRootFolder()
		{
			dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", throwOnError: true));
			service.Connect();
			return service.GetFolder("\\");
		}

		private static T Try<T>(Func<T> action)
		{
			try
			{
				return action();
			}
			catch (Exception ex) when (ex is COMException || ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
			{
				throw new BitlockerException(Strings.Get("TaskSchedulerFailed", ex.Message.Trim()), ex);
			}
		}
	}
}
