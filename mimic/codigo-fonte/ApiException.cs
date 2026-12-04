using System;

namespace ArcadeHub
{
	public class ApiException : Exception
	{
		public int Status;

		public ApiException(string message, int status)
			: base(message)
		{
			Status = status;
		}
	}
}
