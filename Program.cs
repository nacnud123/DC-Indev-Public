using DCI.Core;

Console.WriteLine("=== DuncanCraft Indev ===");
Console.WriteLine("By: Duncan Armstrong");
Console.WriteLine("Don't forget to star the repo and have fun!");

Console.WriteLine();

using var game = new Game(1280, 720, "DuncanCraft Indev");
game.Run();
