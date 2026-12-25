using System.Diagnostics.CodeAnalysis;
using Replay.Encoding.Archives;

namespace Replay.Unreal.Parsing;

/// <summary>What a replicated array can hold. A payload beyond these limits is malformed or misread.</summary>
/// <remarks>
/// <c>Name</c> names the array in read errors. With <c>MayEndEarly</c> the payload may stop where a length, element or
/// field would start; without it, the zeros that end the array and its elements are required.
/// </remarks>
internal sealed record RepLayoutArrayLimits(
    string Name,
    int MaxElements,
    int MaxFieldsPerElement = int.MaxValue,
    int MaxFieldBits = int.MaxValue,
    bool MayEndEarly = false);

/// <summary>
/// Walks the wire form of a replicated <c>TArray</c>: its length, then every changed element as its index followed by
/// the handle and payload of each changed field. Indexes and handles are sent one higher than they are, because a zero
/// ends the element or the array.
/// </summary>
internal ref struct RepLayoutArrayReader
{
    private readonly FBitArchive _archive;
    private readonly RepLayoutArrayLimits _limits;
    private int _fieldCount;

    public RepLayoutArrayReader(FBitArchive archive, RepLayoutArrayLimits limits)
    {
        _archive = archive;
        _limits = limits;
        if (IsAtAllowedEnd) return;

        var count = archive.ReadIntPacked();
        if (count > (uint)limits.MaxElements)
        {
            throw InvalidCount(count, $"{limits.Name} declares {count} elements; maximum is {limits.MaxElements}.");
        }

        Count = (int)count;
    }

    /// <summary>The array's length, not how many elements the payload changes.</summary>
    public int Count { get; }

    private readonly bool IsAtAllowedEnd => _limits.MayEndEarly && _archive.AtEnd;

    /// <summary>Moves to the next changed element. False once the array has ended.</summary>
    public bool TryReadElement(out int index)
    {
        index = 0;
        _fieldCount = 0;
        if (IsAtAllowedEnd) return false;

        var encodedIndex = _archive.ReadIntPacked();
        if (encodedIndex == 0) return false;

        if (encodedIndex > (uint)Count)
        {
            throw InvalidCount(
                encodedIndex - 1,
                $"{_limits.Name} element index {encodedIndex - 1} is outside the declared count {Count}.");
        }

        index = (int)(encodedIndex - 1);
        return true;
    }

    /// <summary>Moves to the current element's next changed field. False once the element has ended.</summary>
    public bool TryReadField(out uint handle, [NotNullWhen(true)] out FBitArchive? payload)
    {
        handle = 0;
        payload = null;
        if (IsAtAllowedEnd) return false;

        var encodedHandle = _archive.ReadIntPacked();
        if (encodedHandle == 0) return false;

        if (_fieldCount++ == _limits.MaxFieldsPerElement)
        {
            throw InvalidCount(
                _fieldCount,
                $"{_limits.Name} element has more than {_limits.MaxFieldsPerElement} fields.");
        }

        var bitCount = _archive.ReadIntPacked();
        if (bitCount > (uint)_limits.MaxFieldBits || bitCount > _archive.BitsRemaining)
        {
            throw new ArchiveReadException(
                ArchiveErrorCode.InvalidBitCount,
                _limits.Name,
                _archive.Position,
                _archive.Length,
                bitCount);
        }

        handle = encodedHandle - 1;
        payload = _archive.ReadSubArchive((int)bitCount);
        return true;
    }

    private readonly ArchiveReadException InvalidCount(long requested, string message) => new(
        ArchiveErrorCode.InvalidCount, _limits.Name, _archive.Position, _archive.Length, requested, message);
}
