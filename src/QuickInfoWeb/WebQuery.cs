using System.Net;
using Microsoft.AspNetCore.Http;

namespace QuickInfo
{
    public class WebQuery : Query
    {
        public HttpRequest Request { get; set; }

        public WebQuery(string input) : base(input)
        {
        }

        public string IpAddress
        {
            get
            {
                return Request?.HttpContext.Connection.RemoteIpAddress?.ToString() ?? GetIPAddressTheUglyWay(Request?.HttpContext);
            }
        }

        // https://github.com/aspnet/IISIntegration/issues/17
        private string GetIPAddressTheUglyWay(HttpContext httpContext)
        {
            var xForwardedForHeaderValue = httpContext?.Request.Headers.GetCommaSeparatedValues("X-FORWARDED-FOR");
            if (xForwardedForHeaderValue != null && xForwardedForHeaderValue.Length > 0)
            {
                // The value is "1.2.3.4", "1.2.3.4:5678", "2001:db8::1" or "[2001:db8::1]:443".
                var value = xForwardedForHeaderValue[0].Trim();
                if (IPAddress.TryParse(value, out var ipFromHeader))
                {
                    return ipFromHeader.ToString();
                }

                if (IPEndPoint.TryParse(value, out var endPoint))
                {
                    return endPoint.Address.ToString();
                }
            }

            return "Cannot determine IP address";
        }
    }
}
