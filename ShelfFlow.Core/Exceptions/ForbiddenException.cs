using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.Exceptions
{
    public sealed class ForbiddenException(string message) : Exception(message);
}
