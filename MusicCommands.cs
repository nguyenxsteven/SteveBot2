using Discord;
using Discord.Audio;
using Discord.Commands;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using YoutubeExplode;
using YoutubeExplode.Search;
using YoutubeExplode.Videos.Streams;

// This class holds all the bot commands (/join, /play, /stop, /leave)
// [Group] means all commands in here use the "/" prefix set in Program.cs
public class MusicCommands : ModuleBase<SocketCommandContext>
{
    // The current voice channel connection (null if not connected)
    private static IAudioClient _audioClient;

    // Used to cancel/stop currently playing audio
    private static Process _ffmpegProcess;

    // YoutubeExplode client for searching/streaming YouTube audio
    private static YoutubeClient _youtube = new YoutubeClient();

    // --- /join command ---
    // Makes the bot join the voice channel you're currently in
    [Command("join")]
    public async Task JoinAsync()
    {
        // Check if the user is in a voice channel
        var voiceChannel = (Context.User as IGuildUser)?.VoiceChannel;
        if (voiceChannel == null)
        {
            await ReplyAsync("You need to be in a voice channel to use this command.");
            return;
        }

        // Connect to that voice channel
        _audioClient = await voiceChannel.ConnectAsync();
    }

    // --- /play command ---
    // Searches YouTube for a song and streams it in the voice channel
    // Example: /play never gonna give you up
    [Command("play")]
    public async Task PlayAsync([Remainder] string search)
    {
        // If the bot isn't in a voice channel yet, join the user's channel
        var voiceChannel = (Context.User as IGuildUser)?.VoiceChannel;
        if (_audioClient == null && voiceChannel != null)
        {
            _audioClient = await voiceChannel.ConnectAsync();
        }
        else if (_audioClient == null)
        {
            await ReplyAsync("You need to be in a voice channel.");
            return;
        }

        try
        {
            // Search YouTube for the song (same as ytsearch: in Python)
            await ReplyAsync($"Searching for: {search}...");
            var results = _youtube.Search.GetVideosAsync(search);
            VideoSearchResult video = null;
            await foreach (var result in results)
            {
                video = result;
                break;
            }

            // Get the audio stream URL from the video
            var streamManifest = await _youtube.Videos.Streams.GetManifestAsync(video.Id);
            var streamInfo = streamManifest.GetAudioOnlyStreams().GetWithHighestBitrate();

            await ReplyAsync($"Now playing: {video.Title}");

            // Use FFmpeg to convert and stream the audio to Discord
            // FFmpeg needs to be installed and accessible from the command line
            _ffmpegProcess = Process.Start(new ProcessStartInfo
            {
                FileName = "ffmpeg",
                // -i = input URL, -ac 2 = stereo, -f s16le = raw audio format Discord needs
                Arguments = $"-i \"{streamInfo.Url}\" -ac 2 -f s16le -ar 48000 pipe:1",
                UseShellExecute = false,
                RedirectStandardOutput = true, // We read the audio output from FFmpeg
            });

            // Stream the FFmpeg audio output into Discord's audio channel
            using (var discord = _audioClient.CreatePCMStream(AudioApplication.Mixed))
            {
                await _ffmpegProcess.StandardOutput.BaseStream.CopyToAsync(discord);
                await discord.FlushAsync();
            }
        }
        catch (Exception e)
        {
            await ReplyAsync("Error occurred while processing the song request.");
            Console.WriteLine(e);
        }
    }

    // --- /stop command ---
    // Stops the audio and disconnects from the voice channel
    [Command("stop")]
    public async Task StopAsync()
    {
        // Kill the FFmpeg process if audio is playing
        if (_ffmpegProcess != null && !_ffmpegProcess.HasExited)
        {
            _ffmpegProcess.Kill();
            _ffmpegProcess = null;
        }

        // Disconnect from voice channel
        if (_audioClient != null)
        {
            await _audioClient.StopAsync();
            _audioClient = null;
        }
    }

    // --- /leave command ---
    // Makes the bot leave the voice channel (same as /stop)
    [Command("leave")]
    public async Task LeaveAsync()
    {
        if (_audioClient != null)
        {
            await _audioClient.StopAsync();
            _audioClient = null;
        }
    }
}
