using System.Text;
using System.Text.Json;
using FarNDone.Core.Input;
using static FarNDone.Core.Protocol.ParseResult;

namespace FarNDone.Core.Protocol;

/// <summary>
/// Turns the JSON text sent by the phone into a checked <see cref="ClientMessage"/>.
/// Rule: it NEVER throws. Anything wrong (bad JSON, missing field, value out of range,
/// unknown key...) gives a failed <see cref="ParseResult"/>, never a crash.
/// </summary>
public static class MessageParser
{
    // Our messages are flat ({"v":1,"t":"move",...}): no need to accept deeply nested JSON
    private static readonly JsonDocumentOptions Options = new() { MaxDepth = 4 };

    public static ParseResult Parse(string json)
    {
        // Check the size first: no need to read a huge message
        if (Encoding.UTF8.GetByteCount(json) > ProtocolLimits.MaxMessageBytes)
        {
            return Fail("message is bigger than 4 KB");
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json, Options);
            return ParseMessage(document.RootElement);
        }
        catch (JsonException)
        {
            return Fail("not valid JSON");
        }
    }

    private static ParseResult ParseMessage(JsonElement message)
    {
        if (message.ValueKind != JsonValueKind.Object)
        {
            return Fail("a message must be a JSON object");
        }

        if (ReadInt(message, "v", ProtocolLimits.Version, ProtocolLimits.Version) == null)
        {
            return Fail("\"v\" must be 1");
        }

        // "t" decides which fields we expect next
        return ReadString(message, "t", 32) switch
        {
            "auth" => ParseAuth(message),
            "move" => ParseMove(message),
            "click" => ParseClick(message),
            "btn" => ParseButton(message),
            "scroll" => ParseScroll(message),
            "key" => ParseKey(message),
            "text" => ParseText(message),
            "media" => ParseMedia(message),
            "slide" => ParseSlide(message),
            "ptr" => ParsePointer(message),
            "laser" => ParseLaser(message),
            "ping" => ParsePing(message),
            _ => Fail("missing or unknown \"t\""),
        };
    }

    // ----- One method per message type -----

    private static ParseResult ParseAuth(JsonElement message)
    {
        string? device = ReadString(message, "device", ProtocolLimits.MaxDeviceNameLength);
        // The name is shown on the PC screen: no invisible characters like line breaks
        if (device == null || device.Any(char.IsControl))
        {
            return Fail("auth: \"device\" must be 1 to 64 visible characters");
        }

        bool hasCode = message.TryGetProperty("code", out _);
        bool hasToken = message.TryGetProperty("token", out _);
        if (hasCode == hasToken)
        {
            return Fail("auth: send either \"code\" or \"token\", not both");
        }

        if (hasCode)
        {
            string? code = ReadString(message, "code", ProtocolLimits.PairingCodeLength);
            if (code == null || code.Length != ProtocolLimits.PairingCodeLength || !code.All(char.IsAsciiDigit))
            {
                return Fail("auth: \"code\" must be exactly 6 digits");
            }
            return Ok(new AuthWithCodeMessage(code, device));
        }

        string? token = ReadString(message, "token", ProtocolLimits.MaxTokenLength);
        if (token == null || token.Length < ProtocolLimits.MinTokenLength || !token.All(IsTokenCharacter))
        {
            return Fail("auth: \"token\" must be 32 to 128 letters, digits, '-' or '_'");
        }
        return Ok(new AuthWithTokenMessage(token, device));
    }

    private static ParseResult ParseMove(JsonElement message)
    {
        int? dx = ReadInt(message, "dx", -ProtocolLimits.MaxMove, ProtocolLimits.MaxMove);
        int? dy = ReadInt(message, "dy", -ProtocolLimits.MaxMove, ProtocolLimits.MaxMove);
        if (dx == null || dy == null)
        {
            return Fail("move: \"dx\" and \"dy\" must be whole numbers from -1000 to 1000");
        }
        return Ok(new MoveMessage(dx.Value, dy.Value));
    }

    private static ParseResult ParseClick(JsonElement message)
    {
        MouseButton? button = ReadMouseButton(message);
        int? count = ReadInt(message, "n", 1, 2);
        if (button == null || count == null)
        {
            return Fail("click: needs \"btn\" (left, right, middle) and \"n\" (1 or 2)");
        }
        return Ok(new ClickMessage(button.Value, count.Value));
    }

    private static ParseResult ParseButton(JsonElement message)
    {
        MouseButton? button = ReadMouseButton(message);
        bool? down = ReadBool(message, "down");
        if (button == null || down == null)
        {
            return Fail("btn: needs \"btn\" (left, right, middle) and \"down\" (true or false)");
        }
        return Ok(new ButtonMessage(button.Value, down.Value));
    }

    private static ParseResult ParseScroll(JsonElement message)
    {
        int? dy = ReadInt(message, "dy", -ProtocolLimits.MaxScroll, ProtocolLimits.MaxScroll);
        if (dy == null)
        {
            return Fail("scroll: \"dy\" must be a whole number from -100 to 100");
        }
        return Ok(new ScrollMessage(dy.Value));
    }

    private static ParseResult ParseKey(JsonElement message)
    {
        // The allowed key names (the whitelist from PROTOCOL.md). Any other name is refused.
        Key? key = ReadString(message, "code", 16) switch
        {
            "ArrowRight" => Key.ArrowRight,
            "ArrowLeft" => Key.ArrowLeft,
            "ArrowUp" => Key.ArrowUp,
            "ArrowDown" => Key.ArrowDown,
            "Escape" => Key.Escape,
            "F5" => Key.F5,
            "Space" => Key.Space,
            "Enter" => Key.Enter,
            "Backspace" => Key.Backspace,
            "Tab" => Key.Tab,
            "b" or "B" => Key.B,
            _ => null,
        };
        bool? down = ReadBool(message, "down");
        if (key == null || down == null)
        {
            return Fail("key: needs an allowed \"code\" and \"down\" (true or false)");
        }
        return Ok(new KeyMessage(key.Value, down.Value));
    }

    private static ParseResult ParseText(JsonElement message)
    {
        string? text = ReadString(message, "s", ProtocolLimits.MaxTextLength);
        if (text == null)
        {
            return Fail("text: \"s\" must be 1 to 256 characters");
        }
        return Ok(new TextMessage(text));
    }

    private static ParseResult ParseMedia(JsonElement message)
    {
        MediaCommand? command = ReadString(message, "cmd", 16) switch
        {
            "volUp" => MediaCommand.VolumeUp,
            "volDown" => MediaCommand.VolumeDown,
            "mute" => MediaCommand.Mute,
            "playPause" => MediaCommand.PlayPause,
            "next" => MediaCommand.Next,
            "prev" => MediaCommand.Previous,
            _ => null,
        };
        if (command == null)
        {
            return Fail("media: unknown \"cmd\"");
        }
        return Ok(new MediaMessage(command.Value));
    }

    private static ParseResult ParseSlide(JsonElement message)
    {
        SlideCommand? command = ReadString(message, "cmd", 16) switch
        {
            "next" => SlideCommand.Next,
            "prev" => SlideCommand.Previous,
            "start" => SlideCommand.Start,
            "end" => SlideCommand.End,
            "black" => SlideCommand.Black,
            _ => null,
        };
        if (command == null)
        {
            return Fail("slide: unknown \"cmd\"");
        }
        return Ok(new SlideMessage(command.Value));
    }

    private static ParseResult ParsePointer(JsonElement message)
    {
        // The gyroscope gives decimal numbers (like 2.7): we accept them and round to whole pixels
        double? dx = ReadDouble(message, "dx", -ProtocolLimits.MaxPointer, ProtocolLimits.MaxPointer);
        double? dy = ReadDouble(message, "dy", -ProtocolLimits.MaxPointer, ProtocolLimits.MaxPointer);
        if (dx == null || dy == null)
        {
            return Fail("ptr: \"dx\" and \"dy\" must be numbers from -500 to 500");
        }
        return Ok(new PointerMessage((int)Math.Round(dx.Value), (int)Math.Round(dy.Value)));
    }

    private static ParseResult ParseLaser(JsonElement message)
    {
        bool? on = ReadBool(message, "on");
        if (on == null)
        {
            return Fail("laser: \"on\" must be true or false");
        }
        return Ok(new LaserMessage(on.Value));
    }

    private static ParseResult ParsePing(JsonElement message)
    {
        int? id = ReadInt(message, "id", 0, int.MaxValue);
        if (id == null)
        {
            return Fail("ping: \"id\" must be a whole number from 0");
        }
        return Ok(new PingMessage(id.Value));
    }

    // ----- Small helpers: each one reads ONE field and checks it -----
    // They return null when the field is missing, has the wrong type or is out of range.

    private static int? ReadInt(JsonElement message, string name, int min, int max)
    {
        if (message.TryGetProperty(name, out JsonElement field)
            && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out int value) // false for 2.5 or for numbers too big for an int
            && value >= min && value <= max)
        {
            return value;
        }
        return null;
    }

    private static double? ReadDouble(JsonElement message, string name, double min, double max)
    {
        if (message.TryGetProperty(name, out JsonElement field)
            && field.ValueKind == JsonValueKind.Number
            && field.TryGetDouble(out double value)
            && value >= min && value <= max)
        {
            return value;
        }
        return null;
    }

    private static bool? ReadBool(JsonElement message, string name)
    {
        if (!message.TryGetProperty(name, out JsonElement field))
        {
            return null;
        }
        return field.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null, // "true" written as a string, or 1, is refused
        };
    }

    /// <summary>Reads a text field of 1 to maxLength characters.</summary>
    private static string? ReadString(JsonElement message, string name, int maxLength)
    {
        if (!message.TryGetProperty(name, out JsonElement field) || field.ValueKind != JsonValueKind.String)
        {
            return null;
        }
        string text;
        try
        {
            text = field.GetString()!;
        }
        catch (InvalidOperationException)
        {
            // Broken Unicode, like "\ud800" (half of an emoji): the JSON library throws here.
            // Found by the test StrangeInput_NeverThrows.
            return null;
        }
        return text.Length >= 1 && text.Length <= maxLength ? text : null;
    }

    private static MouseButton? ReadMouseButton(JsonElement message)
    {
        return ReadString(message, "btn", 16) switch
        {
            "left" => MouseButton.Left,
            "right" => MouseButton.Right,
            "middle" => MouseButton.Middle,
            _ => null,
        };
    }

    // Tokens made by the PC only contain these characters, so nothing else can be valid
    private static bool IsTokenCharacter(char c) => char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_';
}