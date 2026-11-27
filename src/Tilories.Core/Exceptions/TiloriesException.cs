using System;

namespace Tilories.Core.Exceptions;

public class TiloriesException : Exception
{
    public TiloriesException(string message)
        : base(message)
    {
    }

    public TiloriesException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
