using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using FileSorter.Models;

namespace FileSorter.Services;

public interface IRuleEngine
{
    List<SortRule> LoadRules(string path);
    void SaveRules(string path, List<SortRule> rules);
    List<SortRule> GetDefaultRules();
    List<SortRule> GetDefaultRulesWithExplanations();
}

public class RuleEngine : IRuleEngine
{
    public List<SortRule> LoadRules(string path)
    {
        if (!File.Exists(path))
            return GetDefaultRules();

        try
        {
            var json = File.ReadAllText(path);
            var rules = JsonSerializer.Deserialize<List<SortRule>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? GetDefaultRules();
            return rules;
        }
        catch
        {
            return GetDefaultRules();
        }
    }

    public void SaveRules(string path, List<SortRule> rules)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(rules, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }

    public List<SortRule> GetDefaultRules()
    {
        return new List<SortRule>
        {
            new SortRule
            {
                Name = "Invoices",
                Pattern = "invoice",
                DestinationFolder = "Finance\\Invoices",
                Priority = 1,
                MatchFileName = true
            },
            new SortRule
            {
                Name = "Resumes",
                Pattern = "resume",
                DestinationFolder = "Career\\Resumes",
                Priority = 2,
                MatchFileName = true
            },
            new SortRule
            {
                Name = "Contracts",
                Pattern = "contract",
                DestinationFolder = "Legal\\Contracts",
                Priority = 3,
                MatchFileName = true
            },
            new SortRule
            {
                Name = "Photos",
                Pattern = "",
                DestinationFolder = "Photos",
                Priority = 999,
                MatchExtension = true,
                Extensions = new[] { ".jpg", ".jpeg", ".png", ".webp" }
            }
        };
    }

    public List<SortRule> GetDefaultRulesWithExplanations()
    {
        return new List<SortRule>
        {
            new SortRule
            {
                Name = "Invoices",
                Description = "Files with 'invoice' in the name → Finance/Invoices",
                Pattern = "invoice",
                DestinationFolder = "Finance\\Invoices",
                Priority = 1,
                MatchFileName = true
            },
            new SortRule
            {
                Name = "Resumes",
                Description = "Files with 'resume' in the name → Career/Resumes",
                Pattern = "resume",
                DestinationFolder = "Career\\Resumes",
                Priority = 2,
                MatchFileName = true
            },
            new SortRule
            {
                Name = "Contracts",
                Description = "Files with 'contract' in the name → Legal/Contracts",
                Pattern = "contract",
                DestinationFolder = "Legal\\Contracts",
                Priority = 3,
                MatchFileName = true
            },
            new SortRule
            {
                Name = "Photos (extensions)",
                Description = "Image files by extension → Photos",
                Pattern = "",
                DestinationFolder = "Photos",
                Priority = 999,
                MatchExtension = true,
                Extensions = new[] { ".jpg", ".jpeg", ".png", ".webp" }
            }
        };
    }
}
