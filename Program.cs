using Discord;
using Discord.Commands;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Reflection;
using System.Threading.Tasks;
class Program
{
    // The main Discord client that connects to Discord's API
    private DiscordSocketClient _client;

    // The command service that handles our bot commands like /play, /join, etc.
    private CommandService _commands;

    // Dependency injection container (lets us share objects between classes)
    private IServiceProvider _services;

    static async Task Main(string[] args)
    {
        // Start the bot and keep it running
        await new Program().RunBotAsync();
    }

    public async Task RunBotAsync()
    {
        // Set up Discord client with the permissions it needs
        var config = new DiscordSocketConfig
        {
            GatewayIntents = GatewayIntents.AllUnprivileged | GatewayIntents.MessageContent
        };

        _client = new DiscordSocketClient(config);
        _commands = new CommandService();

        // Set up services (like a toolbox the bot can use)
        _services = new ServiceCollection()
            .AddSingleton(_client)
            .AddSingleton(_commands)
            .BuildServiceProvider();

        // Hook up the event handlers
        _client.Log += LogAsync;
        _client.MessageReceived += HandleCommandAsync;
        _client.Ready += () =>
        {
            Console.WriteLine($"Logged in as {_client.CurrentUser}");
            return Task.CompletedTask;
        };

        // Load all the command classes (like MusicCommands.cs)
        await _commands.AddModulesAsync(Assembly.GetEntryAssembly(), _services);

        // Get the bot token from environment variables (same as Python's os.getenv)
        string token = Environment.GetEnvironmentVariable("DISCORD_TOKEN");

        // Connect and log in to Discord
        await _client.LoginAsync(TokenType.Bot, token);
        await _client.StartAsync();

        // Keep the bot running forever
        await Task.Delay(-1);
    }

    // Handles any incoming message and checks if it's a command
    private async Task HandleCommandAsync(SocketMessage msg)
    {
        var message = msg as SocketUserMessage;
        if (message == null) return;

        // Ignore messages from other bots
        if (message.Author.IsBot) return;

        int argPos = 0;

        // Check if the message starts with "/" (our command prefix)
        if (!message.HasCharPrefix('/', ref argPos)) return;

        // Execute the command
        var context = new SocketCommandContext(_client, message);
        await _commands.ExecuteAsync(context, argPos, _services);
    }

    // Logs Discord events to the console
    private Task LogAsync(LogMessage log)
    {
        Console.WriteLine(log.ToString());
        return Task.CompletedTask;
    }
}
