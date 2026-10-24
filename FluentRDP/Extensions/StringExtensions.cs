using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace FluentRDP.Extensions;

/// <summary>
/// Extensions methods for type <see cref="string"></see>
/// </summary>
internal static partial class StringExtensions
{
    /// <summary>
    /// Determines whether the given value is a valid hostname or IP address, optionally followed
    /// by an RDP port. Supported formats: hostname, IPv4, IPv6, hostname:port, IPv4:port,
    /// [IPv6], and [IPv6]:port.
    /// </summary>
    public static bool IsValidHostname([NotNullWhen(true)] this string? ipaddressOrHostname)
        => ipaddressOrHostname.TryParseHostAndPort(out _, out _);

    /// <summary>
    /// Parses a hostname or IP address with an optional port.
    /// IPv6 addresses with a port must be enclosed in brackets (e.g. "[2001:db8::1]:3389");
    /// an unbracketed IPv6 address is treated as an address without a port.
    /// </summary>
    public static bool TryParseHostAndPort(this string? hostAndPort, out string host, out int? port)
    {
        host = string.Empty;
        port = null;

        if (string.IsNullOrWhiteSpace(hostAndPort))
            return false;

        var value = hostAndPort.Trim();

        if (value.StartsWith('['))
        {
            var closingBracket = value.IndexOf(']');
            if (closingBracket < 0)
                return false;

            var ipv6Host = value[1..closingBracket];
            if (!IPAddress.TryParse(ipv6Host, out var ipv6Address) ||
                ipv6Address.AddressFamily != AddressFamily.InterNetworkV6)
                return false;

            var remainder = value[(closingBracket + 1)..];
            if (remainder.Length > 0)
            {
                if (remainder[0] != ':' || !TryParsePort(remainder[1..], out var bracketedPort))
                    return false;

                port = bracketedPort;
            }

            host = ipv6Host;
            return true;
        }

        // Without brackets a colon is part of the IPv6 address itself, not a port separator.
        if (IPAddress.TryParse(value, out var address) && address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            host = value;
            return true;
        }

        var portSeparatorIndex = value.LastIndexOf(':');
        if (portSeparatorIndex >= 0)
        {
            if (!TryParsePort(value[(portSeparatorIndex + 1)..], out var parsedPort))
                return false;

            host = value[..portSeparatorIndex];
            port = parsedPort;
        }
        else
        {
            host = value;
        }

        return IsValidHost(host);
    }

    private static bool IsValidHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
            return false;

        host = host.Trim();

        // Length limit for a FQDN in ASCII (after IDN conversion)
        // Max 253 characters for the whole name, 63 per label
        var hostWithoutTrailingDot = host.TrimEnd('.');
        if (string.IsNullOrEmpty(hostWithoutTrailingDot) || hostWithoutTrailingDot.Length > 253)
            return false;

        if (IPAddress.TryParse(host, out _))
            return true;

        string asciiHost;
        try { asciiHost = ToAscii(host); }
        catch (ArgumentException) { return false; }

        // Now validate the ASCII (LDH / punycode) form
        if (asciiHost.Length > 253)
            return false;

        // Remove optional trailing dot for label checks
        var hostNoDot = asciiHost.TrimEnd('.');

        // Regex for each label: 1–63 chars, alnum or hyphen, no leading/trailing hyphen
        var labelRegex = ValidHostnameRegex();

        var asciiLabels = hostNoDot.Split('.');
        foreach (var label in asciiLabels)
        {
            if (label.Length is 0 or > 63)
                return false;

            if (!labelRegex.IsMatch(label))
                return false;
        }

        return true;
    }

    private static bool TryParsePort(string portValue, out int port)
        => int.TryParse(portValue, NumberStyles.None, CultureInfo.InvariantCulture, out port)
           && port is >= 1 and <= 65535;

    /// <summary>
    /// Extracts username and domain from a string value.
    /// Supports formats: 'User', 'DOMAIN\user', and 'user@domain'.
    /// </summary>
    /// <param name="value">The string value to parse. Can be in format: 'User', 'DOMAIN\user', or 'user@domain'.</param>
    /// <returns>A tuple containing the username and domain (domain may be null if not specified).</returns>
    public static (string username, string? domain) ParseUsernameAndDomain(this string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return (string.Empty, null);

        // Check for DOMAIN\user format
        var partsByBackslash = value.Split('\\', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (partsByBackslash.Length == 2)
        {
            var domain = partsByBackslash[0];
            var username = partsByBackslash[1];
            return (username, domain);
        }

        // Check for user@domain format
        var partsByAt = value.Split('@', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (partsByAt.Length == 2)
        {
            var username = partsByAt[0];
            var domain = partsByAt[1];
            return (username, domain);
        }

        // Plain username format
        return (value, null);
    }

    /// <summary>
    /// Combines username and domain into a single string.
    /// Returns format: 'DOMAIN\user' if domain is provided, otherwise returns just the username.
    /// </summary>
    /// <param name="username">The username to combine.</param>
    /// <param name="domain">The domain to combine with the username. Can be null or empty.</param>
    /// <returns>The combined username and domain in 'DOMAIN\user' format, or just the username if domain is not provided.</returns>
    public static string? CombineUsernameAndDomain(this string? username, string? domain)
    {
        if (string.IsNullOrWhiteSpace(username))
            return null;

        if (string.IsNullOrWhiteSpace(domain))
            return username;

        return $"{domain}\\{username}";
    }

    public static int Fnv1A32(this string input)
    {
        unchecked
        {
            const uint offset = 2166136261;
            const uint prime = 16777619;
            var hash = offset;
            foreach (var character in input)
            {
                hash ^= character;
                hash *= prime;
            }
            return (int)hash;
        }
    }

    /// <summary>
    /// Converts a Unicode hostname to its ASCII representation using IDNA.
    /// </summary>
    /// <param name="ipaddressOrHostname">The hostname to convert.</param>
    /// <returns>The ASCII representation (with punycode) of the hostname.</returns>
    private static string ToAscii(string ipaddressOrHostname)
    {
        var idn = new IdnMapping();
        // Process each label separately to keep any trailing dot correct
        var labels = ipaddressOrHostname.TrimEnd('.').Split('.');
        for (var i = 0; i < labels.Length; i++)
            labels[i] = idn.GetAscii(labels[i]);

        var asciiHost = string.Join(".", labels);

        // Preserve a trailing dot if present (rooted FQDN)
        if (ipaddressOrHostname.EndsWith('.'))
            asciiHost += ".";

        return asciiHost;
    }

    /// <summary>
    /// Regex for each label: 1–63 chars, alphanumeric or hyphen, no leading/trailing hyphen
    /// </summary>
    /// <returns></returns>
    [GeneratedRegex(@"^[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?$", RegexOptions.Compiled)]
    private static partial Regex ValidHostnameRegex();
}