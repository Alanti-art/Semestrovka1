using MiniHttpServer.ORM;
using MyHttpServer.Controlers.frameworks.Аttributes;
using MyHttpServer.frameworks;
using MyHttpServer.frameworks.HttpResponses;
using MyHttpServer.frameworks.Аttributes;
using MyHttpServer.Models;
using System;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MyHttpServer.Controllers
{
    [HttpController("comment")]
    public class CommentsController : ControllerBase
    {
        private static string ConnectionString
        {
            get
            {
                var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText("settings.json"));
                return settings.ConnectionString;
            }
        }




        [GET("comments")]
        public IHttpResponseTypeResult List()
        {
            var orm = new OrmContext(ConnectionString);
            var comments = orm.GetAllAsync<Comment>("Comments").Result;
            return Json(comments);
        }

        [POST("add")]
        public IHttpResponseTypeResult Add([FormData] string name, [FormData] string text, [FormData] string rating)
        {
            string error1 = "";
            string error2 = "";

            if (string.IsNullOrWhiteSpace(name) || !Regex.IsMatch(name.Trim(), @"^[A-Za-zА-Яа-яЁё0-9 _-]{2,50}$"))
            {
                error1 = "Имя: 2–50 символов, без спецсимволов.";
            }
            if (string.IsNullOrWhiteSpace(text) || text.Trim().Length < 3 || text.Trim().Length > 1000)
            {
                error2 = "Текст: от 3 до 1000 символов.";
            }

            if (error1 != "" || error2 !="")
            {
                Context.Response.StatusCode = 400;

                return Html("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Ошибка</title></head>" +
                "<body><h2>Комментарий не добавлен</h2><p style=\"color:red;\">" + error1 + " " + error2 + "</p>" +
                "<a href=\"/\">Вернуться назад</a></body></html>");

            }

            var orm = new OrmContext(ConnectionString);
            orm.InsertAsync("Comments", new Comment
            {
                Name = name ?? "",
                Text = text ?? "",
                Rating = rating ?? "",
                CreatedAt = DateTime.Now
            }).Wait();

            Context.Response.StatusCode = 302;
            Context.Response.Headers.Add("Location", "/");
            return Html("");
        }
    }
}
