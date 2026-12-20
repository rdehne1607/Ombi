using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Markdig;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Ombi.Attributes;

namespace Ombi.Controllers.V2
{
    [Admin]
    public class SystemController : V2Controller
    {
        private readonly IWebHostEnvironment _hosting;
        private readonly HttpClient _client;

        public SystemController(IWebHostEnvironment hosting, IHttpClientFactory httpClientFactory)
        {
            _hosting = hosting;
            _client = httpClientFactory.CreateClient();
        }

        [HttpGet("news")]
        public async Task<IActionResult> GetNews()
        {
            var result = await _client.GetAsync("https://raw.githubusercontent.com/Ombi-app/Ombi.News/main/README.md");
            var content = await result.Content.ReadAsStringAsync();
            var md = Markdown.ToHtml(content);
            return Ok(md);
        }

        private static System.Collections.Generic.IEnumerable<string> LogFiles(string directory)
        {
            return MediaStorage.MediaStore.Owns(directory)
                ? MediaStorage.MediaStore.Entries(directory, false).Where(f => f.EndsWith(".txt"))
                : Directory.EnumerateFiles(directory, "*.txt", SearchOption.TopDirectoryOnly);
        }

        [HttpGet("logs")]
        public IActionResult GetLogFiles()
        {
            var logsFolder = Path.Combine(string.IsNullOrEmpty(Ombi.Helpers.StartupSingleton.Instance.StoragePath) ? _hosting.ContentRootPath : Helpers.StartupSingleton.Instance.StoragePath, "Logs");
            var files = LogFiles(logsFolder)
                .Select(Path.GetFileName)
                .OrderByDescending(name => name);

            return Ok(files);
        }

        [HttpGet("logs/{logFileName}")]
        public async Task<IActionResult> ReadLogFile(string logFileName)
        {
            var logsFolder = Path.Combine(string.IsNullOrEmpty(Ombi.Helpers.StartupSingleton.Instance.StoragePath) ? _hosting.ContentRootPath : Helpers.StartupSingleton.Instance.StoragePath, "Logs");
            var files = LogFiles(logsFolder);
            var matchingFile = files.FirstOrDefault(x => Path.GetFileName(x).Equals(logFileName));
            if (matchingFile != null)
            {
                using var fs = MediaStorage.MediaStore.Open(matchingFile);
                using StreamReader reader = new(fs);
                return Ok(await reader.ReadToEndAsync());
            }
            return NotFound();
        }

        [HttpGet("logs/download/{logFileName}")]
        public IActionResult Download(string logFileName)
        {
            var logsFolder = Path.Combine(string.IsNullOrEmpty(Ombi.Helpers.StartupSingleton.Instance.StoragePath) ? _hosting.ContentRootPath : Helpers.StartupSingleton.Instance.StoragePath, "Logs");
            var files = LogFiles(logsFolder);
            var matchingFile = files.FirstOrDefault(x => Path.GetFileName(x).Equals(logFileName));
            if (matchingFile != null)
            {
                return File(MediaStorage.MediaStore.Open(matchingFile), "application/octet-stream", logFileName);
            }
            return NotFound();
        }
    }
}