using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using YierPet.Windows.Core;

// Use the Windows renderer at build time so frame timing, transparency and
// walk stabilization stay identical. Never read a user's personal library.
var dest = Path.GetFullPath(args.Single());
var root = Path.GetFullPath("content/wechat");
var lib = new StickerLibrary(new AppSettings(), root, Path.Combine(dest, ".no-user-content"));
var clips = new Dictionary<string, object>();
int frames = 0;
foreach (var asset in lib.Assets)
{
    string id = asset.Id;
    string dir = Directory.CreateDirectory(Path.Combine(dest, "frames", id)).FullName;
    var info = lib.SemanticFor(id);
    clips.Add(id, new {
        role = asset.Role, name = asset.Name, action = info?.ObservedAction,
        source = asset.SourceLabel, times = asset.DurationsMs,
        available = asset.Reviewed && lib.IsEnabled(asset), walk = asset.IsLocomotion
    });
    for (int i = 0; i < asset.FrameCount; i++)
    {
        var frame = lib.Frame(asset, i, stabilizeLocomotion: asset.IsLocomotion);
        double scale = 360.0 / Math.Max(frame.PixelWidth, frame.PixelHeight);
        if (scale < 1) frame = new TransformedBitmap(frame, new ScaleTransform(scale, scale));
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(frame));
        using var file = File.Create(Path.Combine(dir, $"{i}.png"));
        encoder.Save(file);
        frames++;
    }
}
var rules = lib.AvailableInteractions.ToArray();
var json = JsonSerializer.Serialize(new { clips, rules }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
File.WriteAllText(Path.Combine(dest, "data.js"), "const data = " + json + ";");
File.Copy("windows/DeskScene/dist/scene.html", Path.Combine(dest, "scene.html"), true);
File.Copy("windows/DeskScene/LICENSE", Path.Combine(dest, "YIERBUBU-LICENSE.txt"), true);
File.Copy("content/wechat/README.md", Path.Combine(dest, "Sticker-Sources.md"), true);
foreach (var path in Directory.GetFiles(root, "catalog*.json")) File.Copy(path, Path.Combine(dest, Path.GetFileName(path)), true);
Console.WriteLine($"{clips.Count} clips, {frames} frames, {rules.Length} available interactions.");

foreach (var role in new[] { "yier", "bubu" }) File.Copy(Path.Combine(root, "baseline", role + ".png"), Path.Combine(dest, "frames", role + ".png"), true);
foreach (var file in new[] { "world.js", "keys.txt", "library.html", "library.js", "bridge.js" }) File.Copy(Path.Combine("macos", file), Path.Combine(dest, file), true);

// The existing Windows icon already contains PNG representations.
using var ico = new BinaryReader(File.OpenRead("windows/YierPet.Windows/Assets/app-icon.ico"));
using var output = File.Create(Path.Combine(dest, "AppIcon.icns"));
void BigEndian(int value) => output.Write(BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(value)));
output.Write("icns"u8); BigEndian(0);
ico.BaseStream.Position = 4;
var count = ico.ReadUInt16();
for (int i = 0; i < count; i++)
{
    ico.BaseStream.Position = 6 + i * 16;
    var type = ico.ReadByte() switch { 16 => "icp4", 32 => "icp5", 64 => "icp6", 128 => "ic07", 0 => "ic08", _ => null };
    if (type is null) continue;
    ico.BaseStream.Position += 7;
    int bytes = ico.ReadInt32();
    ico.BaseStream.Position = ico.ReadInt32();
    var png = ico.ReadBytes(bytes);
    if (png.Length != bytes || png[0] != 137) throw new InvalidDataException("Expected embedded PNG icon");
    output.Write(System.Text.Encoding.ASCII.GetBytes(type)); BigEndian(bytes + 8); output.Write(png);
}
output.Position = 4;
BigEndian(checked((int)output.Length));
