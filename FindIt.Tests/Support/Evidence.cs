namespace FindIt.Tests.Support
{
    // Writes the measured results of the quality tests to FindIt.Tests/TestResults/evidence,
    // so they can be copied into the Milestone 3 report.
    public static class Evidence
    {
        public static string Write(string fileName, IEnumerable<string> lines)
        {
            string folder = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "TestResults", "evidence");
            Directory.CreateDirectory(folder);

            string path = Path.GetFullPath(Path.Combine(folder, fileName));
            List<string> content = new List<string> { $"Generated {DateTime.Now:yyyy-MM-dd HH:mm:ss}", "" };
            content.AddRange(lines);
            File.WriteAllLines(path, content);
            return path;
        }
    }
}
