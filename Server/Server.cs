
using System;
using System.Net;
using System.Threading.Tasks;
using System.IO;
using System.Text;
using System.Text.Json;
internal class Server
{
readonly string _HOST = "http://localhost:8080/";
readonly string _LOCALHOST_IP = "http://127.0.0.1:8080/";
readonly String _WWWROOT = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "wwwroot"));
private readonly Student[] _students =
{
    new Student { Id = 1, Name = "Anna", Surname = "Koval", Group = "PD-31" },
    new Student { Id = 2, Name = "Ivan", Surname = "Shevchenko", Group = "PD-31" },
    new Student { Id = 3, Name = "Maria", Surname = "Bondar", Group = "PD-32" },
    new Student { Id = 4, Name = "Oleh", Surname = "Melnyk", Group = "PD-32" },
    new Student { Id = 5, Name = "Sofia", Surname = "Tkachenko", Group = "PD-33" },
    new Student { Id = 6, Name = "Dmytro", Surname = "Kravets", Group = "PD-33" },
    new Student { Id = 7, Name = "Helen", Surname = "Moroz", Group = "PD-31" },
    new Student { Id = 8, Name = "Max", Surname = "Lysenko", Group = "PD-32" },
    new Student { Id = 9, Name = "Nazar", Surname = "Rudenko", Group = "PD-34" },
    new Student { Id = 10, Name = "Iryna", Surname = "Polishchuk", Group = "PD-34" }
};

public Server(string[]? args = null)
{
}

public async Task RunServer()
{
    Console.WriteLine("WWWROOT: " + _WWWROOT);
    HttpListener server = new HttpListener();
    server.Prefixes.Add(_HOST);
    server.Prefixes.Add(_LOCALHOST_IP);
    server.Start();
    Console.WriteLine($"Server has been started {_HOST}");
    while (true)
    {
        try{
        HttpListenerContext context = await server.GetContextAsync();
        Console.WriteLine("Handling request");
        HttpListenerRequest request = context.Request;
        Console.WriteLine("Received request: " + request.HttpMethod + " " + request.Url);
        
        HttpListenerResponse resp = context.Response;
        if (request.HttpMethod == "GET")
        {
            string? param = request.Url?.AbsolutePath;
            Console.WriteLine(param);
            if (param == null)
            {
                param = "/";
            }

            if (param == "/")
            {
                var queryString = request.QueryString;
                User user = new User
                {
                    Login = queryString["login"],
                    Pwd = queryString["pwd"]
                };

                Console.WriteLine($"QUERY PARAMS : {user.Login} {user.Pwd}");
                Console.WriteLine(JsonSerializer.Serialize(user));
            }

            if (param.StartsWith("/student", StringComparison.OrdinalIgnoreCase))
            {
                await HandleStudentRequest(request, resp, param);
            }
            else
            {
                string page = GetPageName(param);
                string filePath = Path.Combine(_WWWROOT, "pages", page);
                Console.WriteLine("FilePath: " + filePath);
                Console.WriteLine("Full path: " + Path.GetFullPath(filePath));
                Console.WriteLine("File exists: " + File.Exists(filePath));
                if (File.Exists(filePath))
                {
                    string html = await File.ReadAllTextAsync(filePath);
                    byte[] bytes = Encoding.UTF8.GetBytes(html);
                    resp.ContentLength64 = bytes.Length;
                    resp.ContentType = GetContentType(Path.GetExtension(filePath));
                    resp.StatusCode = 200;
                    using(Stream output = resp.OutputStream)
                    {
                        await output.WriteAsync(bytes, 0, bytes.Length);
                    }
                }
                else
                {
                    string notFoundPath = Path.Combine(_WWWROOT, "pages", "notfound.html");
                    if (File.Exists(notFoundPath))
                    {
                        string html = await File.ReadAllTextAsync(notFoundPath);
                        byte[] bytes = Encoding.UTF8.GetBytes(html);
                        resp.ContentLength64 = bytes.Length;
                        resp.ContentType = "text/html; charset=UTF-8";
                        resp.StatusCode = 404;
                        using(Stream output = resp.OutputStream)
                        {
                            await output.WriteAsync(bytes, 0, bytes.Length);
                        }
                    }
                    else
                    {
                        resp.StatusCode = 404;
                    }
                }
            }
        }
        else if (request.HttpMethod == "POST")
        {
            string body = "";
            User? user = null;
            bool isJson = request.ContentType != null && request.ContentType.Contains("application/json");
            using (var reader = new StreamReader(request.InputStream, request.ContentEncoding))
            {
                body = await reader.ReadToEndAsync();
                try
                {
                    if (isJson)
                    {
                        user = JsonSerializer.Deserialize<User>(body, new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });
                    }
                    else
                    {
                        user = ParseFormUser(body);
                    }

                    Console.WriteLine(user);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.Message);
                }
            }

            string login = WebUtility.HtmlEncode(user?.Login ?? "");
            if (isJson)
            {
                string responseText = $"JSON received. Login: {login}";
                byte[] bytes = Encoding.UTF8.GetBytes(responseText);
                resp.ContentLength64 = bytes.Length;
                resp.ContentType = "text/plain; charset=UTF-8";
                resp.StatusCode = 200;
                using(Stream output = resp.OutputStream)
                {
                    await output.WriteAsync(bytes, 0, bytes.Length);
                }
            }
            else
            {
                await WriteHtml(resp, $"<h1>Form received</h1><p>Login: {login}</p><p><a href=\"/\">Back to home</a></p>");
            }
        }
        else
        {
            resp.StatusCode = 405;
        }
        
        resp.Close();
        }
        catch (Exception ex)
        {
            Console.WriteLine("Error: " + ex.Message);
        }
}
}

private string GetContentType(string extension)
{
    switch (extension.ToLower())
    {
        case ".html": return "text/html; charset=UTF-8";
        case ".css": return "text/css";
        case ".js": return "application/javascript";
        default: return "text/plain";
    }
}
private string GetPageName(string param)
{
    if (string.IsNullOrWhiteSpace(param) || param == "/")
    {
        return "index.html";
    }

return param.TrimStart('/');
}

private async Task HandleStudentRequest(HttpListenerRequest request, HttpListenerResponse resp, string param)
{
    string[] pathParts = param.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

    if (pathParts.Length == 2 && int.TryParse(pathParts[1], out int id))
    {
        Student? student = _students.FirstOrDefault(item => item.Id == id);

        if (student == null)
        {
            await WriteHtml(resp, $"<h1>Student not found</h1><p>Student with id {id} was not found.</p>", 404);
            return;
        }

        await WriteHtml(resp, $"<h1>Student</h1><p>{RenderStudent(student)}</p>");
        return;
    }

    string? name = request.QueryString["Name"];
    string? group = request.QueryString["Group"];
    IEnumerable<Student> students = _students;

    if (!string.IsNullOrWhiteSpace(name))
    {
        students = students.Where(student => student.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
    }

    if (!string.IsNullOrWhiteSpace(group))
    {
        students = students.Where(student => student.Group.Contains(group, StringComparison.OrdinalIgnoreCase));
    }

    await WriteHtml(resp, "<h1>Students</h1>" + RenderStudentList(students));
}

private User ParseFormUser(string body)
{
    User user = new User();
    string[] pairs = body.Split('&', StringSplitOptions.RemoveEmptyEntries);

    foreach (string pair in pairs)
    {
        string[] parts = pair.Split('=', 2);
        string key = WebUtility.UrlDecode(parts[0]);
        string value = parts.Length > 1 ? WebUtility.UrlDecode(parts[1]) : "";

        if (key == "login")
        {
            user.Login = value;
        }
        else if (key == "pwd")
        {
            user.Pwd = value;
        }
    }

    return user;
}

private string RenderStudentList(IEnumerable<Student> students)
{
    StringBuilder html = new StringBuilder();
    html.Append("<ul>");

    foreach (Student student in students)
    {
        html.Append("<li>");
        html.Append(RenderStudent(student));
        html.Append("</li>");
    }

    html.Append("</ul>");
    return html.ToString();
}

private string RenderStudent(Student student)
{
    return $"{student.Id}. {WebUtility.HtmlEncode(student.Name)} {WebUtility.HtmlEncode(student.Surname)}, group: {WebUtility.HtmlEncode(student.Group)}";
}

private async Task WriteHtml(HttpListenerResponse resp, string body, int statusCode = 200)
{
    string html = "<!DOCTYPE html><html lang=\"uk\"><head><meta charset=\"UTF-8\"><title>Students</title></head><body>" + body + "</body></html>";
    byte[] bytes = Encoding.UTF8.GetBytes(html);
    resp.ContentLength64 = bytes.Length;
    resp.ContentType = "text/html; charset=UTF-8";
    resp.StatusCode = statusCode;

    using(Stream output = resp.OutputStream)
    {
        await output.WriteAsync(bytes, 0, bytes.Length);
    }
}
}

class User
{
    public string? Login { get; set; } = null;
    public string? Pwd { get; set; } = null;

    public override string ToString()
    {
        return $"Login: {Login}, Pwd: {Pwd}";
    }
}

public class Student
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Surname { get; set; } = string.Empty;
    public string Group { get; set; } = string.Empty;
}
