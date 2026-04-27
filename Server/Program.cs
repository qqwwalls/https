namespace myHHTPS;

internal class Program
{
    static async Task Main(string[] args)
    {
        try
        {
            await new Server(args).RunServer();
        }
        catch (Exception ex)
        {
            Console.WriteLine("Error: " + ex.Message);
        }
    }
}
