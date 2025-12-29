using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace CodeRunner.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CodeRunnerController : ControllerBase
    {
        [HttpPost("run-cpp")]
        public async Task<IActionResult> RunCpp([FromBody] CodeRunRequest request)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "CppRun_" + Guid.NewGuid());
            Directory.CreateDirectory(tempDir);

            string cppPath = Path.Combine(tempDir, "program.cpp");
            string exePath = Path.Combine(tempDir, "program.exe");

            try
            {
                // --- 1. Сохраняем код ---
                await System.IO.File.WriteAllTextAsync(cppPath, request.Code);

                // --- 2. Компиляция (только один раз) ---
                var compileError = await CompileCppAsync(cppPath, exePath);
                if (!string.IsNullOrEmpty(compileError))
                {
                    return Ok(new
                    {
                        Outputs = new List<string>(),
                        CompileError = compileError
                    });
                }

                // --- 3. Запуск программы на всех входах ---
                var outputs = new List<string>();
                foreach (var input in request.Inputs)
                {
                    string result = await RunExeAsync(exePath, input);
                    outputs.Add(result);
                }

                return Ok(new
                {
                    OutputList = outputs,
                    ErrorInfo = ""
                });
            }
            finally
            {
                // --- 4. Гарантированная очистка ---
                try
                {
                    if (Directory.Exists(tempDir))
                        Directory.Delete(tempDir, true);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[WARN] Не удалось удалить {tempDir}: {ex.Message}");
                }
            }
        }

        private async Task<string> CompileCppAsync(string cppPath, string exePath)
        {
            var psi = new ProcessStartInfo
            {
                WorkingDirectory = @"E:\msys64\ucrt64\bin",
                FileName = "E:\\msys64\\ucrt64\\bin\\g++",
                Arguments = $"\"{cppPath}\" -o \"{exePath}\" -static -static-libgcc -static-libstdc++",
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi)!;
            string errors = await proc.StandardError.ReadToEndAsync();
            proc.WaitForExit();

            return string.IsNullOrWhiteSpace(errors) ? "" : errors;
        }

        private async Task<string> RunExeAsync(string exePath, string input)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi)!;
            await proc.StandardInput.WriteAsync(input);
            proc.StandardInput.Close();

            string output = await proc.StandardOutput.ReadToEndAsync();
            proc.WaitForExit(3000);

            return output;
        }
    }

    public class CodeRunRequest
    {
        public string Code { get; set; } = "";
        public List<string> Inputs { get; set; } = new();
    }
}
