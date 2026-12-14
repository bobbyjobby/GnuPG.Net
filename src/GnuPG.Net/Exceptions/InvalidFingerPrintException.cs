#region License
/*
    Copyright (c) 2011 Jimmy Gilles <jimmygilles@gmail.com>
 
    This file is part of GpgApi.

    GpgApi is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, version 3 of the License.

    GpgApi is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with GpgApi. If not, see <http://www.gnu.org/licenses/>.
*/
#endregion License

using System;
using System.Runtime.Serialization;

namespace GpgApi
{
    /// <summary>Thrown when a <see cref="GpgApi.FingerPrint"/> is created from an invalid fingerprint.</summary>
    /// <remarks>Check the fingerprint first with <see cref="GpgApi.FingerPrint.IsValid"/>.</remarks>
    [Serializable]
    public class InvalidFingerPrintException : GpgApiException
    {
        /// <summary>Initializes a new instance with a default message.</summary>
        public InvalidFingerPrintException() { }

        /// <summary>Initializes a new instance with the specified error message.</summary>
        public InvalidFingerPrintException(String message) : base(message) { }

        /// <summary>Initializes a new instance with the specified error message and inner exception.</summary>
        public InvalidFingerPrintException(String message, Exception innerException) : base(message, innerException) { }

        /// <summary>Initializes a new instance from serialized data (kept for GpgApi 1.x compatibility).</summary>
        protected InvalidFingerPrintException(SerializationInfo info, StreamingContext context) : base(info, context) { }
    }
}
