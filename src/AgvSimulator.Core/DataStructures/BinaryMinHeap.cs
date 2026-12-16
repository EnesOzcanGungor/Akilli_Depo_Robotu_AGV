namespace AgvSimulator.Core.DataStructures;

/// <summary>
/// Sıfırdan kodlanmış ikili minimum yığın (Binary Min-Heap) veri yapısı.
/// Ekleme ve en küçük elemanı çıkarma işlemleri O(log N) karmaşıklığındadır.
/// </summary>
public sealed class BinaryMinHeap<T>
{
    private readonly BinaryMinHeap<T, ComparisonComparer> _inner;

    public BinaryMinHeap(Comparison<T> comparison, int initialCapacity = 64)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        _inner = new BinaryMinHeap<T, ComparisonComparer>(new ComparisonComparer(comparison), initialCapacity);
    }

    public int Count => _inner.Count;
    public bool IsEmpty => _inner.IsEmpty;
    public void Push(T item) => _inner.Push(item);
    public T Pop() => _inner.Pop();
    public T Peek() => _inner.Peek();
    public void Clear() => _inner.Clear();

    private readonly struct ComparisonComparer(Comparison<T> comparison) : IComparer<T>
    {
        public int Compare(T? x, T? y) => comparison(x!, y!);
    }
}

/// <summary>
/// Struct karşılaştırıcı ile delege çağrı yükünü ortadan kaldıran yüksek performanslı ikili minimum yığın.
/// </summary>
internal sealed class BinaryMinHeap<T, TComparer> where TComparer : IComparer<T>
{
    private T[] _items;
    private int _count;
    private readonly TComparer _comparer;

    public BinaryMinHeap(TComparer comparer, int initialCapacity = 64)
    {
        _comparer = comparer;
        if (initialCapacity < 4)
        {
            initialCapacity = 4;
        }

        _items = new T[initialCapacity];
        _count = 0;
    }

    public int Count => _count;

    public bool IsEmpty => _count == 0;

    public void Push(T item)
    {
        if (_count == _items.Length)
        {
            Array.Resize(ref _items, _items.Length * 2);
        }

        _items[_count] = item;
        SiftUp(_count);
        _count++;
    }

    public T Pop()
    {
        if (_count == 0)
        {
            throw new InvalidOperationException("Yığın boş.");
        }

        T root = _items[0];
        _count--;
        _items[0] = _items[_count];
        _items[_count] = default!;
        if (_count > 0)
        {
            SiftDown(0);
        }

        return root;
    }

    public T Peek()
    {
        if (_count == 0)
        {
            throw new InvalidOperationException("Yığın boş.");
        }

        return _items[0];
    }

    public void Clear()
    {
        if (_count > 0)
        {
            Array.Clear(_items, 0, _count);
            _count = 0;
        }
    }

    private void SiftUp(int index)
    {
        T target = _items[index];
        while (index > 0)
        {
            int parentIndex = (index - 1) >> 1;
            T parent = _items[parentIndex];
            if (_comparer.Compare(target, parent) >= 0)
            {
                break;
            }

            _items[index] = parent;
            index = parentIndex;
        }

        _items[index] = target;
    }

    private void SiftDown(int index)
    {
        T target = _items[index];
        int half = _count >> 1;

        while (index < half)
        {
            int leftIndex = (index << 1) + 1;
            int rightIndex = leftIndex + 1;

            int bestChildIndex = leftIndex;
            T bestChild = _items[leftIndex];

            if (rightIndex < _count && _comparer.Compare(_items[rightIndex], bestChild) < 0)
            {
                bestChildIndex = rightIndex;
                bestChild = _items[rightIndex];
            }

            if (_comparer.Compare(target, bestChild) <= 0)
            {
                break;
            }

            _items[index] = bestChild;
            index = bestChildIndex;
        }

        _items[index] = target;
    }
}
