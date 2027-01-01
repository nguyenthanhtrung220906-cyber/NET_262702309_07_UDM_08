using Chat.Shared.Models;
using Chat.Shared.Protocol;

namespace Chat.Server.Storage;

public sealed class MessageStore
{
    private readonly object _sync = new();

    // Tin nhắn sắp theo Sequence tăng dần
    private readonly SortedDictionary<
        long,
        MessageEntry> _messagesBySequence = new();

    // Tra cứu theo MessageId
    private readonly Dictionary<
        Guid,
        MessageEntry> _messagesById = new();

    // Sequence hiện tại
    private long _sequence;

    // Số tin tối đa
    private readonly int _capacity;

    public MessageStore(
        int capacity = ProtocolConstants.ServerMessageCapacity)
    {
        if (capacity < 1
            || capacity > ProtocolConstants.ServerMessageCapacity)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                capacity,
                $"Sức chứa phải từ 1 đến "
                + $"{ProtocolConstants.ServerMessageCapacity}.");
        }

        _capacity = capacity;
    }

    public int Capacity => _capacity;

    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _messagesById.Count;
            }
        }
    }

    public long CurrentSequence
    {
        get
        {
            lock (_sync)
            {
                return _sequence;
            }
        }
    }

    // Cấp Sequence đồng bộ
    public long NextSequence()
    {
        lock (_sync)
        {
            _sequence++;
            return _sequence;
        }
    }

    // Lưu bản ghi mới
    public bool TryAdd(ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (message.MessageId == Guid.Empty)
        {
            return false;
        }

        if (message.Sequence <= 0)
        {
            return false;
        }

        lock (_sync)
        {
            // Không cho trùng MessageId hoặc Sequence
            if (_messagesById.ContainsKey(
                    message.MessageId))
            {
                return false;
            }

            if (_messagesBySequence.ContainsKey(
                    message.Sequence))
            {
                return false;
            }

            // Nếu kho đầy thì loại tin cũ nhất không bị giữ
            while (_messagesBySequence.Count >= _capacity)
            {
                if (!TryEvictOldestUnpinned())
                {
                    return false;
                }
            }

            var entry = new MessageEntry(message);

            _messagesBySequence.Add(
                message.Sequence,
                entry);

            _messagesById.Add(
                message.MessageId,
                entry);

            if (message.Sequence > _sequence)
            {
                _sequence = message.Sequence;
            }

            return true;
        }
    }

    // Tra cứu nhanh theo MessageId
    // Không giữ bản ghi, dùng khi chỉ đọc ngay
    public bool TryGet(
        Guid messageId,
        out ChatMessage? message)
    {
        lock (_sync)
        {
            if (_messagesById.TryGetValue(
                    messageId,
                    out MessageEntry? entry))
            {
                message = entry.Message;
                return true;
            }
        }

        message = null;
        return false;
    }

    // Giữ bản ghi trong lúc xử lý/chuyển tin
    // Phải Dispose lease khi dùng xong
    public bool TryAcquire(
        Guid messageId,
        out MessageLease? lease)
    {
        lock (_sync)
        {
            if (!_messagesById.TryGetValue(
                    messageId,
                    out MessageEntry? entry))
            {
                lease = null;
                return false;
            }

            entry.PinCount++;
            lease = new MessageLease(this, entry);
            return true;
        }
    }

    // Xóa một bản ghi nếu không bị giữ
    public bool TryRemove(Guid messageId)
    {
        lock (_sync)
        {
            if (!_messagesById.TryGetValue(
                    messageId,
                    out MessageEntry? entry))
            {
                return false;
            }

            if (entry.PinCount > 0)
            {
                return false;
            }

            _messagesById.Remove(messageId);
            _messagesBySequence.Remove(
                entry.Message.Sequence);

            return true;
        }
    }

    // Reset kho và Sequence khi Server chạy lại
    public void Reset()
    {
        lock (_sync)
        {
            _messagesBySequence.Clear();
            _messagesById.Clear();
            _sequence = 0;
        }
    }

    // Loại bản ghi cũ nhất đang không bị giữ
    private bool TryEvictOldestUnpinned()
    {
        long? sequenceToRemove = null;

        foreach (KeyValuePair<
                     long,
                     MessageEntry> pair
                 in _messagesBySequence)
        {
            if (pair.Value.PinCount == 0)
            {
                sequenceToRemove = pair.Key;
                break;
            }
        }

        if (!sequenceToRemove.HasValue)
        {
            return false;
        }

        MessageEntry entry =
            _messagesBySequence[
                sequenceToRemove.Value];

        _messagesBySequence.Remove(
            sequenceToRemove.Value);

        _messagesById.Remove(
            entry.Message.MessageId);

        return true;
    }

    private void Release(MessageEntry entry)
    {
        lock (_sync)
        {
            if (entry.PinCount > 0)
            {
                entry.PinCount--;
            }
        }
    }

    internal sealed class MessageEntry
    {
        public MessageEntry(ChatMessage message)
        {
            Message = message;
        }

        public ChatMessage Message { get; }

        public int PinCount { get; set; }
    }

    // Dùng để giữ bản ghi trong quá trình xử lý
    public sealed class MessageLease : IDisposable
    {
        private readonly MessageStore _store;
        private readonly MessageEntry _entry;
        private int _disposed;

        internal MessageLease(
            MessageStore store,
            MessageEntry entry)
        {
            _store = store;
            _entry = entry;
        }

        public ChatMessage Message => _entry.Message;

        public void Dispose()
        {
            if (Interlocked.Exchange(
                    ref _disposed,
                    1) == 0)
            {
                _store.Release(_entry);
            }
        }
    }
}