/// The one order of cards in a row of the Office (D-575): by the place in the row (Today first),
/// then by the order the owner gave them, then by number. The twin of CardOrder.cs.
extension OfficeCard {
    var rowKey: (Int, Double, Int) { (when.rank, order, number) }
}

extension Sequence where Element == OfficeCard {
    public func inRow() -> [OfficeCard] {
        Array(self).stableSorted { $0.rowKey < $1.rowKey }
    }
}
