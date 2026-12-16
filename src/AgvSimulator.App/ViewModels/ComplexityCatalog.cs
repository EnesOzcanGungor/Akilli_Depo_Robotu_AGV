namespace AgvSimulator.App.ViewModels;

public sealed class ComplexityInfoRow
{
    public string Algorithm { get; init; } = string.Empty;
    public string Paradigm { get; init; } = string.Empty;
    public string BestTime { get; init; } = string.Empty;
    public string AverageTime { get; init; } = string.Empty;
    public string WorstTime { get; init; } = string.Empty;
    public string SpaceComplexity { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
}

public static class ComplexityCatalog
{
    public static IReadOnlyList<ComplexityInfoRow> GetRows() =>
    [
        new ComplexityInfoRow
        {
            Algorithm = "Dijkstra",
            Paradigm = "Graf / Açgözlü",
            BestTime = "O((V + E) log V)",
            AverageTime = "O((V + E) log V)",
            WorstTime = "O((V + E) log V)",
            SpaceComplexity = "O(V)",
            Notes = "Hedefe yönelmez; tüm yönlere yayılır, negatif olmayan ağırlıklarda kesin optimaldir."
        },
        new ComplexityInfoRow
        {
            Algorithm = "A* Search (Manhattan)",
            Paradigm = "Graf + Sezgisel",
            BestTime = "O(d)",
            AverageTime = "O(E log V) altı",
            WorstTime = "O((V + E) log V)",
            SpaceComplexity = "O(V)",
            Notes = "Admissible Manhattan sezgiseli ile aynı optimal maliyeti çok daha az kare tarayarak bulur."
        },
        new ComplexityInfoRow
        {
            Algorithm = "0/1 Knapsack (DP)",
            Paradigm = "Dinamik Programlama",
            BestTime = "O(N · W)",
            AverageTime = "O(N · W)",
            WorstTime = "O(N · W)",
            SpaceComplexity = "O(W + N·W/64)",
            Notes = "Bit-paketlenmiş karar matrisiyle tek sepet için kesin maksimum öncelik puanını verir."
        },
        new ComplexityInfoRow
        {
            Algorithm = "Greedy (Öncelik/Yük)",
            Paradigm = "Açgözlü (Sezgisel)",
            BestTime = "O(N log N)",
            AverageTime = "O(N log N)",
            WorstTime = "O(N log N)",
            SpaceComplexity = "O(N)",
            Notes = "Puan/yük oranına göre sıralayıp ekler; hızlıdır ancak 0/1 kısıtında optimal garanti etmez."
        },
        new ComplexityInfoRow
        {
            Algorithm = "Greedy FFD Bin Packing",
            Paradigm = "Açgözlü + Segment Tree",
            BestTime = "O(N log N)",
            AverageTime = "O(N log N + N log B)",
            WorstTime = "O(N log N + N log B)",
            SpaceComplexity = "O(N + B)",
            Notes = "Max-Segment-Tree ile O(log B) sürede uygun ilk kutuyu bularak tüm ürünleri böler."
        },
        new ComplexityInfoRow
        {
            Algorithm = "Merge Sort",
            Paradigm = "Böl ve Yönet (D&C)",
            BestTime = "O(N log N)",
            AverageTime = "O(N log N)",
            WorstTime = "O(N log N)",
            SpaceComplexity = "O(N)",
            Notes = "Kararlıdır (stable); acil teslimat saatlerini en kötü durumda bile O(N log N)'de sıralar."
        },
        new ComplexityInfoRow
        {
            Algorithm = "Quick Sort (Median-3)",
            Paradigm = "Böl ve Yönet (Yerinde)",
            BestTime = "O(N log N)",
            AverageTime = "O(N log N)",
            WorstTime = "O(N²)",
            SpaceComplexity = "O(log N)",
            Notes = "Ek tampon dizi ayırmaz; Merge Sort'a kıyasla yarı yarıya bellek tahsisiyle sıralar."
        },
        new ComplexityInfoRow
        {
            Algorithm = "Çok Duraklı Tur",
            Paradigm = "En Yakın Komşu / Held-Karp DP",
            BestTime = "O(K² + K·(V+E) log V)",
            AverageTime = "O(K²·2^K) (K≤12)",
            WorstTime = "O(K²·2^K + K²·(V+E) log V)",
            SpaceComplexity = "O(K·2^K + V)",
            Notes = "En Yakın Komşu hızlıdır; Held-Karp DP (K≤12) engelli/ağırlıklı depoda kesin en kısa turu bulur."
        }
    ];
}
