using FarNDone.Core.Input;
using FarNDone.Core.Protocol;

namespace FarNDone.Tests;

/// <summary>
/// The parser is the door between the network and the PC.
/// These tests check that every valid message gets in, and everything else stays out.
/// </summary>
public class MessageParserTests
{
    private const string Token64 = "a8f5c2d3e91b40748123abcdef9876543210fedcba0123456789abcdef123456";

    // ----- Valid messages: the examples from docs/PROTOCOL.md -----

    [Fact]
    public void Auth_WithCode()
    {
        var message = ParseValid("""{"v":1,"t":"auth","code":"482913","device":"Pixel 7"}""");
        Assert.Equal(new AuthWithCodeMessage("482913", "Pixel 7"), message);
    }

    [Fact]
    public void Auth_WithToken()
    {
        var message = ParseValid($$"""{"v":1,"t":"auth","token":"{{Token64}}","device":"Pixel 7"}""");
        Assert.Equal(new AuthWithTokenMessage(Token64, "Pixel 7"), message);
    }

    [Fact]
    public void Move() =>
        Assert.Equal(new MoveMessage(12, -4), ParseValid("""{"v":1,"t":"move","dx":12,"dy":-4}"""));

    [Fact]
    public void Click() =>
        Assert.Equal(new ClickMessage(MouseButton.Left, 2), ParseValid("""{"v":1,"t":"click","btn":"left","n":2}"""));

    [Fact]
    public void Button() =>
        Assert.Equal(new ButtonMessage(MouseButton.Right, true), ParseValid("""{"v":1,"t":"btn","btn":"right","down":true}"""));

    [Fact]
    public void Scroll() =>
        Assert.Equal(new ScrollMessage(-3), ParseValid("""{"v":1,"t":"scroll","dy":-3}"""));

    [Fact]
    public void Key() =>
        Assert.Equal(new KeyMessage(Core.Input.Key.ArrowRight, true), ParseValid("""{"v":1,"t":"key","code":"ArrowRight","down":true}"""));

    [Theory]
    [InlineData("b")]
    [InlineData("B")]
    public void Key_SmallAndCapitalB_AreTheSameKey(string code) =>
        Assert.Equal(new KeyMessage(Core.Input.Key.B, false), ParseValid($$"""{"v":1,"t":"key","code":"{{code}}","down":false}"""));

    [Fact]
    public void Text() =>
        Assert.Equal(new TextMessage("hello"), ParseValid("""{"v":1,"t":"text","s":"hello"}"""));

    [Theory]
    [InlineData("volUp", MediaCommand.VolumeUp)]
    [InlineData("volDown", MediaCommand.VolumeDown)]
    [InlineData("mute", MediaCommand.Mute)]
    [InlineData("playPause", MediaCommand.PlayPause)]
    [InlineData("next", MediaCommand.Next)]
    [InlineData("prev", MediaCommand.Previous)]
    public void Media(string cmd, MediaCommand expected) =>
        Assert.Equal(new MediaMessage(expected), ParseValid($$"""{"v":1,"t":"media","cmd":"{{cmd}}"}"""));

    [Theory]
    [InlineData("next", SlideCommand.Next)]
    [InlineData("prev", SlideCommand.Previous)]
    [InlineData("start", SlideCommand.Start)]
    [InlineData("end", SlideCommand.End)]
    [InlineData("black", SlideCommand.Black)]
    public void Slide(string cmd, SlideCommand expected) =>
        Assert.Equal(new SlideMessage(expected), ParseValid($$"""{"v":1,"t":"slide","cmd":"{{cmd}}"}"""));

    [Fact]
    public void Pointer_DecimalsAreRounded() =>
        Assert.Equal(new PointerMessage(3, -2), ParseValid("""{"v":1,"t":"ptr","dx":2.7,"dy":-2.2}"""));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Laser(bool on) =>
        Assert.Equal(new LaserMessage(on), ParseValid($$"""{"v":1,"t":"laser","on":{{(on ? "true" : "false")}}}"""));

    [Fact]
    public void Ping() =>
        Assert.Equal(new PingMessage(42), ParseValid("""{"v":1,"t":"ping","id":42}"""));

    [Fact]
    public void FieldOrder_DoesNotMatter() =>
        Assert.Equal(new MoveMessage(1, 2), ParseValid("""{"dy":2,"t":"move","dx":1,"v":1}"""));

    [Fact]
    public void ExtraFields_AreIgnored() =>
        Assert.Equal(new PingMessage(1), ParseValid("""{"v":1,"t":"ping","id":1,"extra":"x"}"""));

    // ----- Limits: the edge values are accepted, one step further is refused -----

    [Theory]
    [InlineData(1000, true)]
    [InlineData(-1000, true)]
    [InlineData(1001, false)]
    [InlineData(-1001, false)]
    public void Move_Range(int dx, bool valid) =>
        Assert.Equal(valid, MessageParser.Parse($$"""{"v":1,"t":"move","dx":{{dx}},"dy":0}""").IsValid);

    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    [InlineData(-101, false)]
    public void Scroll_Range(int dy, bool valid) =>
        Assert.Equal(valid, MessageParser.Parse($$"""{"v":1,"t":"scroll","dy":{{dy}}}""").IsValid);

    [Theory]
    [InlineData(256, true)]
    [InlineData(257, false)]
    public void Text_Length(int length, bool valid) =>
        Assert.Equal(valid, MessageParser.Parse($$"""{"v":1,"t":"text","s":"{{new string('a', length)}}"}""").IsValid);

    [Theory]
    [InlineData(64, true)]
    [InlineData(65, false)]
    public void DeviceName_Length(int length, bool valid) =>
        Assert.Equal(valid, MessageParser.Parse($$"""{"v":1,"t":"auth","code":"123456","device":"{{new string('a', length)}}"}""").IsValid);

    [Fact]
    public void MessageBiggerThan4KB_IsRefused()
    {
        string json = $$"""{"v":1,"t":"text","s":"hi","padding":"{{new string('x', 5000)}}"}""";
        Assert.False(MessageParser.Parse(json).IsValid);
    }

    // ----- Invalid messages: they must be refused, never crash -----

    [Theory]
    [InlineData("")]                                        // empty
    [InlineData("hello")]                                   // not JSON
    [InlineData("{\"v\":1,\"t\":\"move\"")]                 // cut in the middle
    [InlineData("[1,2,3]")]                                 // JSON, but not an object
    [InlineData("null")]
    [InlineData("""{"t":"ping","id":1}""")]                 // no version
    [InlineData("""{"v":2,"t":"ping","id":1}""")]           // unknown version
    [InlineData("""{"v":"1","t":"ping","id":1}""")]         // version written as text
    [InlineData("""{"v":1,"id":1}""")]                      // no type
    [InlineData("""{"v":1,"t":"shutdown"}""")]              // unknown type
    [InlineData("""{"v":1,"t":"move","dx":1}""")]           // missing dy
    [InlineData("""{"v":1,"t":"move","dx":"1","dy":0}""")]  // number written as text
    [InlineData("""{"v":1,"t":"move","dx":1.5,"dy":0}""")]  // move needs whole numbers
    [InlineData("""{"v":1,"t":"move","dx":99999999999,"dy":0}""")] // too big even for an int
    [InlineData("""{"v":1,"t":"click","btn":"left","n":3}""")]     // triple click does not exist
    [InlineData("""{"v":1,"t":"click","btn":"LEFT","n":1}""")]     // names are case-sensitive
    [InlineData("""{"v":1,"t":"btn","btn":"left","down":"true"}""")] // bool written as text
    [InlineData("""{"v":1,"t":"key","code":"Delete","down":true}""")] // not in the whitelist
    [InlineData("""{"v":1,"t":"key","code":"MediaPlayPause","down":true}""")] // server-only key
    [InlineData("""{"v":1,"t":"text","s":""}""")]           // empty text
    [InlineData("""{"v":1,"t":"media","cmd":"shutdown"}""")]
    [InlineData("""{"v":1,"t":"slide","cmd":"delete"}""")]
    [InlineData("""{"v":1,"t":"ptr","dx":501,"dy":0}""")]
    [InlineData("""{"v":1,"t":"laser"}""")]                  // "on" missing
    [InlineData("""{"v":1,"t":"laser","on":1}""")]           // a number is not true/false
    [InlineData("""{"v":1,"t":"ping","id":-1}""")]
    [InlineData("""{"v":1,"t":"ping","id":{"a":{"b":{"c":{"d":1}}}}}""")] // too deeply nested
    public void InvalidMessages_AreRefused(string json)
    {
        ParseResult result = MessageParser.Parse(json);

        Assert.False(result.IsValid);
        Assert.NotNull(result.Error);
    }

    [Theory]
    [InlineData("""{"v":1,"t":"auth","device":"Pixel"}""")]                           // neither code nor token
    [InlineData($$"""{"v":1,"t":"auth","code":"123456","token":"{{Token64}}","device":"Pixel"}""")] // both
    [InlineData("""{"v":1,"t":"auth","code":"12345","device":"Pixel"}""")]            // 5 digits
    [InlineData("""{"v":1,"t":"auth","code":"1234567","device":"Pixel"}""")]          // 7 digits
    [InlineData("""{"v":1,"t":"auth","code":"12a456","device":"Pixel"}""")]           // a letter
    [InlineData("""{"v":1,"t":"auth","code":123456,"device":"Pixel"}""")]             // number, not text
    [InlineData("""{"v":1,"t":"auth","code":"١٢٣٤٥٦","device":"Pixel"}""")]           // Arabic digits: only 0-9 allowed
    [InlineData("""{"v":1,"t":"auth","code":"123456"}""")]                            // no device
    [InlineData("""{"v":1,"t":"auth","code":"123456","device":""}""")]                // empty device
    [InlineData("""{"v":1,"t":"auth","code":"123456","device":"Pixel\n7"}""")]        // line break in the name
    [InlineData("""{"v":1,"t":"auth","token":"tooShort","device":"Pixel"}""")]
    [InlineData($$"""{"v":1,"t":"auth","token":"{{Token64}};rm -rf","device":"Pixel"}""")] // forbidden characters
    public void InvalidAuth_IsRefused(string json) =>
        Assert.False(MessageParser.Parse(json).IsValid);

    [Theory]
    [InlineData("""{"v":1,"t":"text","s":"\ud800"}""")]              // half of an emoji (broken Unicode)
    [InlineData("""{"v":1,"t":"auth","code":"123456","device":"\udfff"}""")]
    [InlineData("""{"v":1,"t":"ping","id":1e400}""")]                  // number too big for a double
    [InlineData("""{"v":1,"v":2,"t":"ping","id":1}""")]                // same field twice
    [InlineData("﻿{\"v\":1,\"t\":\"ping\",\"id\":1}")]            // invisible mark before the JSON
    public void StrangeInput_NeverThrows(string json)
    {
        // Valid or not does not matter here: it must simply return, not crash
        var exception = Record.Exception(() => MessageParser.Parse(json));
        Assert.Null(exception);
    }

    [Fact]
    public void Token_IsNeverPrinted()
    {
        // If a message is written to a log, the secret token must not appear
        var message = new AuthWithTokenMessage(Token64, "Pixel 7");
        Assert.DoesNotContain(Token64, message.ToString());
    }

    /// <summary>Parses a message that must be valid, and returns it.</summary>
    private static ClientMessage ParseValid(string json)
    {
        ParseResult result = MessageParser.Parse(json);
        Assert.True(result.IsValid, $"Refused: {result.Error}");
        return result.Message;
    }
}