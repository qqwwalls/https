
using System;
using System.Net;
using System.Threading.Tasks;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Web;
using System.Net.Mail;
internal class Server
{
readonly string _HOST = "http://localhost:8080/";
readonly string _LOCALHOST_IP = "http://127.0.0.1:8080/";
readonly String _WWWROOT = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "wwwroot"));
private Student[] _students =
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
                    string html = await RenderPage(filePath);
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
                        string html = await RenderPage(notFoundPath);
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
            string? param = request.Url?.AbsolutePath ?? "/";

            if (param.Equals("/student", StringComparison.OrdinalIgnoreCase))
            {
                await AddStudent(request, resp);
                resp.Close();
                continue;
            }

            string body = "";
            RegistrationUser? user = null;
            bool isJson = request.ContentType != null && request.ContentType.Contains("application/json");
            using (var reader = new StreamReader(request.InputStream, request.ContentEncoding))
            {
                body = await reader.ReadToEndAsync();
                try
                {
                    if (isJson)
                    {
                        user = JsonSerializer.Deserialize<RegistrationUser>(body, new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });
                    }
                    else
                    {
                        var formData = HttpUtility.ParseQueryString(body);
                        user = new RegistrationUser
                        {
                            Login = formData["login"],
                            Email = formData["email"],
                            Password = formData["password"],
                            RepeatPassword = formData["repeatPassword"],
                            Gender = formData["gender"],
                            Agree = IsChecked(formData["agree"])
                        };
                    }

                    Console.WriteLine(user);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.Message);
                }
            }

            List<string> errors = ValidateRegistration(user);
            if (errors.Count == 0)
            {
                EmailSendResult emailResult = await SendRegistrationEmail(user!);
                await WriteJson(resp, new
                {
                    login = user!.Login,
                    email = user.Email,
                    message = "Користувач успішно зареєстрований",
                    emailMessage = emailResult.Message,
                    emailSent = emailResult.IsSent
                });
            }
            else
            {
                await WriteJson(resp, new
                {
                    errors
                }, 400);
            }
        }
        else if (request.HttpMethod == "PUT")
        {
            string? param = request.Url?.AbsolutePath ?? "/";

            if (param.StartsWith("/student", StringComparison.OrdinalIgnoreCase))
            {
                await UpdateStudent(request, resp, param);
            }
            else
            {
                resp.StatusCode = 404;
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

    string page = param.Trim('/');

    if (Path.HasExtension(page))
    {
        return page;
    }

    return page + ".html";
}

private async Task HandleStudentRequest(HttpListenerRequest request, HttpListenerResponse resp, string param)
{
    string[] pathParts = param.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

    if (pathParts.Length == 2 && int.TryParse(pathParts[1], out int id))
    {
        Student? student = _students.FirstOrDefault(item => item.Id == id);

        if (student == null)
        {
            await WriteHtml(resp, $"<h1>Студента не знайдено</h1><p>Студента з id {id} не знайдено.</p>", 404);
            return;
        }

        await WriteHtml(resp, $"<h1>Студент</h1><p>{RenderStudent(student)}</p>");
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

    await WriteHtml(resp, "<h1>Студенти</h1>" + RenderStudentList(students));
}

private async Task AddStudent(HttpListenerRequest request, HttpListenerResponse resp)
{
    Student? student = await ReadStudentFromBody(request);
    List<string> errors = ValidateStudent(student);

    if (errors.Count > 0)
    {
        await WriteJson(resp, new { errors }, 400);
        return;
    }

    if (student!.Id <= 0)
    {
        student.Id = _students.Max(item => item.Id) + 1;
    }
    else if (_students.Any(item => item.Id == student.Id))
    {
        await WriteJson(resp, new
        {
            errors = new[] { $"Студент з id {student.Id} вже існує." }
        }, 400);
        return;
    }

    Array.Resize(ref _students, _students.Length + 1);
    _students[_students.Length - 1] = student;

    await WriteJson(resp, new
    {
        message = "Студента додано",
        student
    }, 201);
}

private async Task UpdateStudent(HttpListenerRequest request, HttpListenerResponse resp, string param)
{
    string[] pathParts = param.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

    if (pathParts.Length != 2 || !int.TryParse(pathParts[1], out int id))
    {
        await WriteJson(resp, new
        {
            errors = new[] { "Для оновлення студента використайте /student/{id}." }
        }, 400);
        return;
    }

    int index = Array.FindIndex(_students, student => student.Id == id);

    if (index == -1)
    {
        await WriteJson(resp, new
        {
            errors = new[] { $"Студента з id {id} не знайдено." }
        }, 404);
        return;
    }

    Student? updatedStudent = await ReadStudentFromBody(request);
    List<string> errors = ValidateStudent(updatedStudent);

    if (errors.Count > 0)
    {
        await WriteJson(resp, new { errors }, 400);
        return;
    }

    updatedStudent!.Id = id;
    _students[index] = updatedStudent;

    await WriteJson(resp, new
    {
        message = "Студента оновлено",
        student = updatedStudent
    });
}

private async Task<Student?> ReadStudentFromBody(HttpListenerRequest request)
{
    using StreamReader reader = new StreamReader(request.InputStream, request.ContentEncoding);
    string body = await reader.ReadToEndAsync();

    if (string.IsNullOrWhiteSpace(body))
    {
        return null;
    }

    bool isJson = request.ContentType != null && request.ContentType.Contains("application/json");

    if (isJson)
    {
        return JsonSerializer.Deserialize<Student>(body, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
    }

    var formData = HttpUtility.ParseQueryString(body);
    int.TryParse(formData["id"], out int id);

    return new Student
    {
        Id = id,
        Name = formData["name"] ?? formData["Name"] ?? string.Empty,
        Surname = formData["surname"] ?? formData["Surname"] ?? string.Empty,
        Group = formData["group"] ?? formData["Group"] ?? string.Empty
    };
}

private List<string> ValidateStudent(Student? student)
{
    List<string> errors = new List<string>();

    if (student == null)
    {
        errors.Add("Дані студента не отримано.");
        return errors;
    }

    if (string.IsNullOrWhiteSpace(student.Name))
    {
        errors.Add("Ім'я обов'язкове.");
    }

    if (string.IsNullOrWhiteSpace(student.Surname))
    {
        errors.Add("Прізвище обов'язкове.");
    }

    if (string.IsNullOrWhiteSpace(student.Group))
    {
        errors.Add("Група обов'язкова.");
    }

    return errors;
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
    return $"{student.Id}. {WebUtility.HtmlEncode(student.Name)} {WebUtility.HtmlEncode(student.Surname)}, група: {WebUtility.HtmlEncode(student.Group)}";
}

private async Task<string> RenderPage(string filePath)
{
    string pageHtml = await File.ReadAllTextAsync(filePath);
    string title = GetTagContent(pageHtml, "title");
    string content = GetTagContent(pageHtml, "body");

    if (string.IsNullOrWhiteSpace(title))
    {
        title = "Travel Site";
    }

    if (string.IsNullOrWhiteSpace(content))
    {
        content = pageHtml;
    }

    return await RenderLayout(title, content);
}

private async Task<string> RenderLayout(string title, string content)
{
    string layoutPath = Path.Combine(_WWWROOT, "layout.html");

    if (!File.Exists(layoutPath))
    {
        return "<!DOCTYPE html><html lang=\"uk\"><head><meta charset=\"UTF-8\"><title>" + WebUtility.HtmlEncode(title) + "</title></head><body>" + content + "</body></html>";
    }

    string layout = await File.ReadAllTextAsync(layoutPath);
    return layout
        .Replace("{{title}}", WebUtility.HtmlEncode(title))
        .Replace("{{content}}", content);
}

private string GetTagContent(string html, string tagName)
{
    string openTag = "<" + tagName;
    string closeTag = "</" + tagName + ">";
    int openTagStart = html.IndexOf(openTag, StringComparison.OrdinalIgnoreCase);

    if (openTagStart == -1)
    {
        return "";
    }

    int contentStart = html.IndexOf(">", openTagStart, StringComparison.OrdinalIgnoreCase);

    if (contentStart == -1)
    {
        return "";
    }

    int contentEnd = html.IndexOf(closeTag, contentStart, StringComparison.OrdinalIgnoreCase);

    if (contentEnd == -1)
    {
        return "";
    }

    return html.Substring(contentStart + 1, contentEnd - contentStart - 1).Trim();
}

private bool IsChecked(string? value)
{
    return value == "true" || value == "on" || value == "1";
}

private List<string> ValidateRegistration(RegistrationUser? user)
{
    List<string> errors = new List<string>();

    if (user == null)
    {
        errors.Add("Дані форми не отримано.");
        return errors;
    }

    if (string.IsNullOrWhiteSpace(user.Login) || user.Login.Length <= 5)
    {
        errors.Add("Логін має бути більше 5-ти символів.");
    }

    if (string.IsNullOrWhiteSpace(user.Email))
    {
        errors.Add("Email не може бути порожнім.");
    }
    else if (!IsValidEmail(user.Email))
    {
        errors.Add("Email має неправильний формат.");
    }

    if (string.IsNullOrWhiteSpace(user.Password))
    {
        errors.Add("Пароль не може бути порожнім.");
    }

    if (user.Password != user.RepeatPassword)
    {
        errors.Add("Паролі не сходяться.");
    }

    if (string.IsNullOrWhiteSpace(user.Gender))
    {
        errors.Add("Оберіть стать.");
    }

    if (!user.Agree)
    {
        errors.Add("Потрібна згода на реєстрацію.");
    }

    return errors;
}

private bool IsValidEmail(string email)
{
    try
    {
        MailAddress address = new MailAddress(email);
        return address.Address == email;
    }
    catch
    {
        return false;
    }
}

private async Task<EmailSendResult> SendRegistrationEmail(RegistrationUser user)
{
    string subject = "Реєстрація виконана успішно";
    string body = $"Вітаємо, {user.Login}!\n\nРеєстрація виконана успішно.";
    string? smtpHost = Environment.GetEnvironmentVariable("SMTP_HOST");
    string? smtpFrom = Environment.GetEnvironmentVariable("SMTP_FROM");

    if (string.IsNullOrWhiteSpace(smtpHost) || string.IsNullOrWhiteSpace(smtpFrom))
    {
        return await SaveRegistrationEmailToFile(user, subject, body);
    }

    int smtpPort = 587;
    string? smtpPortText = Environment.GetEnvironmentVariable("SMTP_PORT");

    if (!string.IsNullOrWhiteSpace(smtpPortText) && int.TryParse(smtpPortText, out int parsedPort))
    {
        smtpPort = parsedPort;
    }

    string? smtpUser = Environment.GetEnvironmentVariable("SMTP_USER");
    string? smtpPassword = Environment.GetEnvironmentVariable("SMTP_PASSWORD");
    bool enableSsl = Environment.GetEnvironmentVariable("SMTP_ENABLE_SSL") != "false";

    try
    {
        using SmtpClient client = new SmtpClient(smtpHost, smtpPort)
        {
            EnableSsl = enableSsl
        };

        if (!string.IsNullOrWhiteSpace(smtpUser) && !string.IsNullOrWhiteSpace(smtpPassword))
        {
            client.Credentials = new NetworkCredential(smtpUser, smtpPassword);
        }

        using MailMessage message = new MailMessage();
        message.From = new MailAddress(smtpFrom);
        message.To.Add(user.Email!);
        message.Subject = subject;
        message.Body = body;

        await client.SendMailAsync(message);
        return new EmailSendResult(true, "Лист про успішну реєстрацію відправлено на email.");
    }
    catch (Exception ex)
    {
        Console.WriteLine("Email error: " + ex.Message);
        return new EmailSendResult(false, "Не вдалося відправити лист: " + ex.Message);
    }
}

private async Task<EmailSendResult> SaveRegistrationEmailToFile(RegistrationUser user, string subject, string body)
{
    string filePath = Path.GetFullPath(Path.Combine(_WWWROOT, "..", "sent-emails.txt"));
    StringBuilder email = new StringBuilder();
    email.AppendLine("-----");
    email.AppendLine("Date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
    email.AppendLine("To: " + user.Email);
    email.AppendLine("Subject: " + subject);
    email.AppendLine();
    email.AppendLine(body);
    email.AppendLine();

    await File.AppendAllTextAsync(filePath, email.ToString(), Encoding.UTF8);
    Console.WriteLine("SMTP не налаштовано. Лист збережено у sent-emails.txt.");
    return new EmailSendResult(false, "SMTP не налаштовано, тому лист збережено у sent-emails.txt.");
}

private async Task WriteJson(HttpListenerResponse resp, object data, int statusCode = 200)
{
    string json = JsonSerializer.Serialize(data, new JsonSerializerOptions
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true
    });
    byte[] bytes = Encoding.UTF8.GetBytes(json);
    resp.ContentLength64 = bytes.Length;
    resp.ContentType = "application/json; charset=UTF-8";
    resp.StatusCode = statusCode;

    using(Stream output = resp.OutputStream)
    {
        await output.WriteAsync(bytes, 0, bytes.Length);
    }
}

private async Task WriteHtml(HttpListenerResponse resp, string body, int statusCode = 200)
{
    string html = await RenderLayout("Студенти", body);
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

class RegistrationUser
{
    public string? Login { get; set; } = null;
    public string? Email { get; set; } = null;
    public string? Password { get; set; } = null;
    public string? RepeatPassword { get; set; } = null;
    public string? Gender { get; set; } = null;
    public bool Agree { get; set; }

    public override string ToString()
    {
        return $"Login: {Login}, Email: {Email}, Password: {Password}, RepeatPassword: {RepeatPassword}, Gender: {Gender}, Agree: {Agree}";
    }
}

class EmailSendResult
{
    public EmailSendResult(bool isSent, string message)
    {
        IsSent = isSent;
        Message = message;
    }

    public bool IsSent { get; }
    public string Message { get; }
}

public class Student
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Surname { get; set; } = string.Empty;
    public string Group { get; set; } = string.Empty;
}
