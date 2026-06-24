using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;

namespace Communication.Core.Utils
{

    public class CustomException : Exception
    {
        //此异常的‘元描述'
        //Error explanation or defualt Message. 
        protected virtual string Descript { get; }
        public virtual int ErrorNo { get; protected set; } = int.MaxValue;


        public CustomException()
        {
        }

        public CustomException(string? message) : base(message)
        {
        }

        public CustomException(string? message, Exception? innerException) : base(message, innerException)
        {
        }

        public CustomException(Exception innexc, string fmtMsg, params object[] args) : base(String.Format(fmtMsg, args), innexc)
        {
        }
    }
    public class WorkflowException : CustomException
    {

        protected override string Descript { get; } = "Instrument encountered workflow error";

        public int WorkFlowErrorNo { get; set; }
        public WorkflowException()
        {
        }

        public WorkflowException(string? message) : base(message)
        {
        }

        public WorkflowException(string? message, Exception? innerException) : base(message, innerException)
        {
        }
    }
}

