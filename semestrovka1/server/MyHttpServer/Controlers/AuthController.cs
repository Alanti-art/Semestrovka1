using ConsoleApp;
using MiniHttpServer.ORM;
using MyHttpServer;
using MyHttpServer.Controlers.frameworks;
using MyHttpServer.Controlers.frameworks.HttpResponses;
using MyHttpServer.Controlers.frameworks.Аttributes;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;


namespace CustomHttpServer.Controllers
{
    [HttpController("auth")]
    public class AuthController : ControllerBase
    {
        private static readonly IHtmlTemplateRenderer Renderer = new HtmlTemplateRenderer();
        private const int SaltSize = 16; 
        private const int KeySize = 32;  
        private const int Iterations = 100_000;
        private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;
        private static string ConnectionString
        {
            get
            {
                var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText("settings.json"));
                return settings.ConnectionString;
            }
        }

        [GET("login")]
        public IHttpResponseTypeResult login()
        {

            return RenderLoginPage();
        }

        [POST("login")]
        public IHttpResponseTypeResult login([FormData] string login, [FormData] string password)
        {
            Console.WriteLine($"Получен login: {login}; пароль {password}.");

            
            var orm = new OrmContext(ConnectionString);
            var users = orm.GetAllAsync<User>("Users").Result;

            User? user = null;

            foreach (var u in users)
            {
                if (string.Equals(u.Login, login, StringComparison.OrdinalIgnoreCase) &&
                    Verify(password, u.Password))
                {
                    user = u;
                    break;
                }
            }


            if (user == null)
            {
                //return RenderLoginPage(
                //    hasError: true,
                //    errorMessage: "Неверный логин или пароль",
                //    login: login ?? string.Empty);


                string hashedPassword = Hash(password);

               
                
                orm.InsertAsync<User>("Users", new User { Login = login, Password = hashedPassword }).Wait();

                var updatedUsers = orm.GetAllAsync<User>("Users").Result;

                foreach (var u in updatedUsers)
                {
                    if (string.Equals(u.Login, login, StringComparison.OrdinalIgnoreCase))
                    {
                        user = u;
                        break;
                    }
                }


            }
            else
            {
               
                if (!Verify(password, user.Password))
                {
                    return RenderLoginPage(
                        hasError: true,
                        errorMessage: "Неверный пароль",
                        login: login ?? string.Empty);
                }
            }

            string sessionId = SessionService.CreateSession(user.Id);

            var cookie = new Cookie("sessionId", sessionId, "/")
            {
                HttpOnly = true,
                Secure = Context.Request.IsSecureConnection,
                Expires = DateTime.UtcNow.AddMinutes(30)
            };

            Context.Response.SetCookie(cookie);


           
            Context.Response.StatusCode = 302;
            Context.Response.Headers.Add("Location", "/characters/manage");
            return Html("");
        }


        [POST("logout")]
        public IHttpResponseTypeResult Logout()
        {
            string? sessionId = Context.Request.Cookies["sessionId"]?.Value;

            SessionService.RemoveSession(sessionId);

            var cookie = new Cookie("sessionId", string.Empty, "/")
            {
                HttpOnly = true,
                Secure = Context.Request.IsSecureConnection,
                Expires = DateTime.UtcNow.AddDays(-1)
            };

            Context.Response.SetCookie(cookie);


            Context.Response.StatusCode = 302; 
            Context.Response.Headers.Add("Location", "/characters/list");
            return Html("");
        }

        private IHttpResponseTypeResult RenderLoginPage(bool hasError = false, string errorMessage = "",
         string login = "")
        {
            string html = Renderer.RenderFromFile(
                Path.Combine(AppContext.BaseDirectory, "static", "login.html"),
                new
                {
                    HasError = hasError,
                    ErrorMessage = WebUtility.HtmlEncode(errorMessage ?? string.Empty),
                    Login = WebUtility.HtmlEncode(login ?? string.Empty)
                });

            return Html(html);
        }

        public static string Hash(string password)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, Algorithm, KeySize);

            return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
        }
        public static bool Verify(string password, string storedHash)
        {
            string[] parts = storedHash.Split('.');
            if (parts.Length != 2)
            {
                return false;
            }

            byte[] salt = Convert.FromBase64String(parts[0]);
            byte[] expectedHash = Convert.FromBase64String(parts[1]);

            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, Algorithm, KeySize);

                
            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }

    }
}
