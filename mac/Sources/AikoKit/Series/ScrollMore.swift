/// Whether something of a zone that scrolls is out of sight before its start and past its end. A point
/// of slack is not more. The twin of ScrollEdges.More on Windows.
public func scrollMore(offset: Double, viewport: Double, extent: Double) -> (start: Bool, end: Bool) {
    (offset > 1, offset + viewport < extent - 1)
}
