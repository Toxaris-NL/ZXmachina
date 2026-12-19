// `zxmachina`: headless runner. Grows from milestone 2 (frame -> PNG) onwards.
using System.Reflection;

var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
Console.WriteLine($"zxmachina {version} (scaffolding, see docs/BUILD_ORDER.md)");
