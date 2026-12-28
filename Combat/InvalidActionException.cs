using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Combat
{
    /// <summary>
    /// Thrown if an Action is taken when it shouldn't be (like the one performing the action is not existing or active in the timeline)
    /// </summary>
    public class InvalidActionException : Exception
    {
        /// <summary>
        /// Creates without a message. Included for completeness
        /// </summary>
        public InvalidActionException() { }
        /// <summary>
        /// Includes why the action is invalid
        /// </summary>
        /// <param name="message"></param>
        public InvalidActionException(string message) : base(message) { }
        /// <summary>
        /// Also includes what exception caused this
        /// </summary>
        /// <param name="message"></param>
        /// <param name="innerException"></param>
        public InvalidActionException(string message, Exception innerException) : base(message, innerException) { }
    }
}
