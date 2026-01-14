using System.Threading.Tasks;

namespace CLIProfessor.Domain.Interfaces;

public interface ILLMService
{
    Task<string> GenerateContentAsync(string prompt);
    Task<float[]> GenerateEmbeddingAsync(string text);
}
