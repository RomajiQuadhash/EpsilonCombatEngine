using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CoreMetrics
{
	/// <summary>
	/// Exception raised when trying to read the time value of a TimeOrNever when it is currently Never
	/// </summary>
	[Serializable]
	public class NeverIsNotATimeException : Exception
	{
        /// <summary>
        /// Makes an exception without a message. This is not recommended, but is provided for completeness.
        /// </summary>
        public NeverIsNotATimeException(): base() { }
		/// <summary>
		/// Initializes a new instance of the NeverIsNotATimeException class with a specified error message.
		/// </summary>
		/// <param name="message">The error message that explains the reason for the exception.</param>
		public NeverIsNotATimeException(string message) : base(message) { }
		/// <summary>
		/// Initializes a new instance of the NeverIsNotATimeException class with a specified error message and a reference to
		/// the inner exception that caused this exception.
		/// </summary>
		/// <param name="message">The error message that explains the reason for the exception.</param>
		/// <param name="inner">The exception that is the cause of the current exception, or null if no inner exception is specified.</param>
		public NeverIsNotATimeException(string message, Exception inner) : base(message, inner) { }
	}
}
