using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Communication.Core.Utils
{
    public static class StringUtils
    {

		public static byte[] StrToByteArray(this string hexString, string split = " ")
		{
			hexString = hexString.Replace(split, "");
			if (hexString.Length % 2 != 0)
			{
				throw new ArgumentException(String.Format(CultureInfo.InvariantCulture, "The binary key cannot have an odd number of digits: {0}", hexString));
			}
			byte[] data = new byte[hexString.Length / 2];
			for (int index = 0; index < data.Length; index++)
			{
				string byteValue = hexString.Substring(index * 2, 2);
				data[index] = byte.Parse(byteValue, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
			}

			return data;
		}


		public static string ByteArray2Str(this byte[] hexString, string split = " ")
		{
			StringBuilder hex = new StringBuilder(hexString.Length * 2);
			foreach (byte b in hexString)
				hex.AppendFormat("{0:x2}"+ split, b);
			return hex.ToString();
		}
	}

}

