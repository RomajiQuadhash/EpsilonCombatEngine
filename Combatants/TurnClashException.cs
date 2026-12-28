using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Combatants;
/// <summary>
/// Exception raised when someone tries to take a turn when there's already one pending or clear the turn when it was already done so
/// </summary>
public class TurnClashException : Exception
{
    /// <summary>
    /// Included for completeness
    /// </summary>
    public TurnClashException() { }
    /// <summary>
    /// Use to tell why the turn clash occurred
    /// </summary>
    /// <param name="message"></param>
    public TurnClashException(string message) : base(message) { }
    /// <summary>
    /// Use if there's an exception that caused this exception
    /// </summary>
    /// <param name="message"></param>
    /// <param name="inner"></param>
    public TurnClashException(string message, Exception inner) : base(message, inner) { }
}
