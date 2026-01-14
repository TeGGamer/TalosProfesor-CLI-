using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace CLIProfessor.Client;

class Program
{
    // Default URL, can be overridden by env var
    private static string ApiUrl => Environment.GetEnvironmentVariable("TALOS_API_URL") ?? "http://localhost:7277/suggest";

    static async Task Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (args.Length == 0)
        {
            PrintHelp();
            return;
        }

        var question = args[0];
        
        // Basic Context Detection
        var os = Environment.OSVersion.Platform.ToString();
        var shell = DetectShell();
        var cwd = Directory.GetCurrentDirectory();

        var request = new SuggestRequest(question, new SuggestContext(os, shell, cwd));

        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
            
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\nThinking... (asking Talos at {ApiUrl})");
            Console.ResetColor();

            var response = await client.PostAsJsonAsync(ApiUrl, request);

            if (!response.IsSuccessStatusCode)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"\nError: API returned {response.StatusCode}");
                var errorContent = await response.Content.ReadAsStringAsync();
                Console.WriteLine(errorContent);
                Console.ResetColor();
                return;
            }

            var suggestion = await response.Content.ReadFromJsonAsync<CommandSuggestionDto>();

            if (suggestion != null)
            {
                PrintSuggestion(suggestion);
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("\nReceived empty response from Talos.");
                Console.ResetColor();
            }
        }
        catch (HttpRequestException ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\nConnection Error: Could not connect to Talos API at {ApiUrl}");
            Console.WriteLine($"Details: {ex.Message}");
            Console.WriteLine("Make sure the API is running (docker-compose up).");
            Console.ResetColor();
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\nUnexpected Error: {ex.Message}");
            Console.ResetColor();
        }
    }

    static void PrintHelp()
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("Talos Professor CLI");
        Console.ResetColor();
        Console.WriteLine("Usage: talos \"your question here\"");
        Console.WriteLine("Example: talos \"how to list files\"");
    }

    static string DetectShell()
    {
        // Simple heuristic
        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
        {
            return "PowerShell/CMD"; 
        }
        
        var shellEnv = Environment.GetEnvironmentVariable("SHELL");
        if (!string.IsNullOrEmpty(shellEnv))
        {
            return Path.GetFileName(shellEnv);
        }

        return "Bash"; // Default fallback
    }

    static void PrintSuggestion(CommandSuggestionDto suggestion)
    {
        Console.WriteLine();
        Console.WriteLine("---------------------------------------------------");
        
        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.Write("[CMD] ");
        Console.ForegroundColor = ConsoleColor.White;
        Console.WriteLine(suggestion.Command);
        
        Console.WriteLine();
        
        Console.ForegroundColor = ConsoleColor.Blue;
        Console.Write("[EXP] ");
        Console.ForegroundColor = ConsoleColor.Gray;
        Console.WriteLine(suggestion.Explanation);
        
        Console.ResetColor();
        Console.WriteLine("---------------------------------------------------");
        Console.WriteLine();
    }
}

// DTOs matching the API
public record SuggestRequest(string NaturalLanguageInput, SuggestContext Context);
public record SuggestContext(string OS, string Shell, string CurrentDirectory);
public record CommandSuggestionDto(string Command, string Explanation);
