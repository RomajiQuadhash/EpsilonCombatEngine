using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Timeline
{
    /// <summary>
    /// Raised by Timeline when an action is attempted that is not allowed in the current phase.
    /// Examples include adding or adjusting events when not in the Open phase, or calling Update when in the Terminated phase.
    /// </summary>
    [Serializable]
    public class InvalidPhaseForActionException: Exception
    {
        /// <summary>
        /// Makes an exception from when the phase is invalid without a message. This is not recommended, but is provided for completeness.
        /// </summary>
        public InvalidPhaseForActionException() : base() { }
        /// <summary>
        /// Makes an exception from when the phase is invalid with a message.
        /// </summary>
        /// <param name="message">Why the phase is invalid</param>
        public InvalidPhaseForActionException(string message) : base(message) { }
        /// <summary>
        /// Makes an exception from when the phase is invalid with a message and an inner exception.
        /// </summary>
        /// <param name="message">Why the phase is invalid</param>
        /// <param name="inner">The inner exception</param>
        public InvalidPhaseForActionException(string message, Exception inner) : base(message, inner) { }
    }
}
