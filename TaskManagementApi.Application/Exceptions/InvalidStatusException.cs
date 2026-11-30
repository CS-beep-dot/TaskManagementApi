using System;
using System.Collections.Generic;
using System.Text;

namespace TaskManagementApi.Application.Exceptions
{
    public class InvalidStatusException : Exception
    {
        public InvalidStatusException(string message) : base(message) { }
    }
}
