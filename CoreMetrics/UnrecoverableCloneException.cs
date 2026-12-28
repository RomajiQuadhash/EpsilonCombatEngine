using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CoreMetrics
{
    /// <summary>
    /// Exception thrown if a clone operation cannot be completed, such as an Event without a timeline.
    /// </summary>
    [Serializable]
    public class UnrecoverableCloneException : Exception
    {
        /// <summary>
        /// Marks that a clone operation cannot be completed without an explanation. This is not recommended, but is provided for completeness.
        /// </summary>
        public UnrecoverableCloneException() : base() { }
        /// <summary>
        /// adds an explanation for why a clone operation cannot be completed.
        /// </summary>
        /// <param name="message">The explanation for why the clone operation cannot be completed.</param>
        public UnrecoverableCloneException(string message) : base(message) { }
        /// <summary>
        /// adds an explanation and an inner exception for why a clone operation cannot be completed.
        /// </summary>
        /// <param name="message">The explanation for why the clone operation cannot be completed.</param>
        /// <param name="inner">The inner exception that caused the clone operation to fail.</param>
        public UnrecoverableCloneException(string message, Exception inner) : base(message, inner) { }
    }
}
