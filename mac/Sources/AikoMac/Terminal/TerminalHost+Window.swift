import AikoKit
import AppKit
import SwiftUI

/// The window from two branches (D-595): the title bar «Aiko · branch» over the title of the system,
/// the left column of the two branches, the main zone with the conversation or a screen of the
/// Office, and one keys line along the bottom. The twin of TerminalPanel.cs.
extension TerminalHost {
    // ---- the window ----

    func makeWindow() -> NSWindow {
        // The bar of Aiko is the title bar (D-392): the title of the system is see-through and empty,
        // and its three buttons stand in the middle of the bar.
        let window = InkCaretWindow(
            contentRect: NSRect(x: 0, y: 0, width: WindowPlace.defaultWidth, height: WindowPlace.defaultHeight),
            styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView],
            backing: .buffered,
            defer: false)
        window.title = Strings.terminalTitle
        window.titleVisibility = .hidden
        window.titlebarAppearsTransparent = true
        window.minSize = NSSize(width: WindowPlace.minWidth, height: WindowPlace.minHeight)
        window.backgroundColor = Theme.nsBackground
        window.isReleasedWhenClosed = false
        window.delegate = self
        place(window, sessions.window)

        let bar = zoomed(TitleBarView(state: state))
        let list = zoomed(ColumnView(state: state))
        listView = list
        self.bar = bar
        let cover = zoomed(StageView(state: state))
        stageCover = cover
        let listHolder = NSView()
        listHolder.wantsLayer = true
        listHolder.layer?.masksToBounds = true
        stage.wantsLayer = true
        stage.layer?.backgroundColor = Theme.nsBackground.cgColor

        let root = NSView()
        let workHolder = NSView()
        workHolder.wantsLayer = true
        workHolder.layer?.masksToBounds = true
        let work = zoomed(WorkPanelView(state: state))
        workView = work
        for view in [bar, listHolder, list, stage, cover, workHolder, work] as [NSView] {
            view.translatesAutoresizingMaskIntoConstraints = false
        }
        root.addSubview(listHolder)
        listHolder.addSubview(list)
        root.addSubview(stage)
        root.addSubview(cover)
        root.addSubview(workHolder)
        workHolder.addSubview(work)
        root.addSubview(bar)
        let keys = zoomed(KeysLineHost(state: state))
        keys.translatesAutoresizingMaskIntoConstraints = false
        root.addSubview(keys)
        keysHost = keys
        let divider = zoomed(columnDividerView())
        divider.translatesAutoresizingMaskIntoConstraints = false
        root.addSubview(divider)
        columnDivider = divider
        let workLine = zoomed(workDividerView())
        workLine.translatesAutoresizingMaskIntoConstraints = false
        root.addSubview(workLine)
        workDivider = workLine

        // The list keeps its width while its column slides, so it is cut, not squeezed.
        let listWidth = listHolder.widthAnchor.constraint(equalToConstant: 0)
        columnRoom = listWidth
        let keysRoom = keys.heightAnchor.constraint(equalToConstant: 0)
        self.keysRoom = keysRoom
        let workRoom = workHolder.widthAnchor.constraint(equalToConstant: 0)
        self.workRoom = workRoom
        let workInner = work.widthAnchor.constraint(equalToConstant: 0)
        self.workInner = workInner
        let barHeight = bar.heightAnchor.constraint(equalToConstant: 0)
        let listInner = list.widthAnchor.constraint(equalToConstant: 0)
        zoomedSizes = (barHeight, listInner)
        NSLayoutConstraint.activate([
            bar.leadingAnchor.constraint(equalTo: root.leadingAnchor),
            bar.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            bar.topAnchor.constraint(equalTo: root.topAnchor),
            barHeight,
            listHolder.leadingAnchor.constraint(equalTo: root.leadingAnchor),
            listHolder.topAnchor.constraint(equalTo: bar.bottomAnchor),
            listHolder.bottomAnchor.constraint(equalTo: keys.topAnchor),
            listWidth,
            list.leadingAnchor.constraint(equalTo: listHolder.leadingAnchor),
            list.topAnchor.constraint(equalTo: listHolder.topAnchor),
            list.bottomAnchor.constraint(equalTo: listHolder.bottomAnchor),
            listInner,
            stage.leadingAnchor.constraint(equalTo: listHolder.trailingAnchor),
            stage.trailingAnchor.constraint(equalTo: workHolder.leadingAnchor),
            workHolder.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            workHolder.topAnchor.constraint(equalTo: bar.bottomAnchor),
            workHolder.bottomAnchor.constraint(equalTo: keys.topAnchor),
            workRoom,
            work.leadingAnchor.constraint(equalTo: workHolder.leadingAnchor),
            work.topAnchor.constraint(equalTo: workHolder.topAnchor),
            work.bottomAnchor.constraint(equalTo: workHolder.bottomAnchor),
            workInner,
            workLine.centerXAnchor.constraint(equalTo: workHolder.leadingAnchor),
            workLine.widthAnchor.constraint(equalToConstant: PaneDivider.grip),
            workLine.topAnchor.constraint(equalTo: bar.bottomAnchor),
            workLine.bottomAnchor.constraint(equalTo: keys.topAnchor),
            stage.topAnchor.constraint(equalTo: bar.bottomAnchor),
            stage.bottomAnchor.constraint(equalTo: keys.topAnchor),
            cover.leadingAnchor.constraint(equalTo: stage.leadingAnchor),
            cover.trailingAnchor.constraint(equalTo: stage.trailingAnchor),
            cover.topAnchor.constraint(equalTo: stage.topAnchor),
            cover.bottomAnchor.constraint(equalTo: stage.bottomAnchor),
            keys.leadingAnchor.constraint(equalTo: root.leadingAnchor),
            keys.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            keys.bottomAnchor.constraint(equalTo: root.bottomAnchor),
            keysRoom,
            divider.centerXAnchor.constraint(equalTo: listHolder.trailingAnchor),
            divider.widthAnchor.constraint(equalToConstant: PaneDivider.grip),
            divider.topAnchor.constraint(equalTo: bar.bottomAnchor),
            divider.bottomAnchor.constraint(equalTo: keys.topAnchor),
        ])
        window.contentView = root
        self.window = window
        layStage()
        applyZoom()
        watchKeys()
        return window
    }

    /// Where the window stood when it was closed last, while that place is still on a screen; the
    /// middle of the first screen otherwise (WindowPlace.fit, the same rule as on Windows).
    func place(_ window: NSWindow, _ saved: WindowPlace?) {
        let place = WindowPlace.fit(saved, Self.screens())
        window.setFrame(Screens.rect(Box(place.left, place.top, place.width, place.height)), display: false)
        if place.maximized != window.isZoomed {
            window.zoom(nil)
        }
    }

    /// A SwiftUI part of the window at the zoom of the window: it follows every change of the zoom.
    func zoomed<Content: View>(_ view: Content) -> ZoomedHostingView<Content> {
        let host = ZoomedHostingView(rootView: view)
        host.zoom = zoom
        // A view that is gone answers false and leaves the list.
        zoomFollowers.append { [weak host] zoom in
            host?.zoom = zoom
            return host != nil
        }
        zoomChecks.append { [weak host] in host.map { $0.seesItsRoomForCheck } }
        return host
    }

    /// The zoom of the window from the settings: 1.15 for 115 % (D-384).
    var zoom: CGFloat { zoomForCheck ?? CGFloat(WindowZoom.scale(Store.settings().windowZoom)) }

    /// The height of the bar in whole points. AppKit keeps the title of the system on whole points,
    /// and a height of 50.6 was put back and set again for ever.
    var barHeight: CGFloat { (TitleBarView.height * zoom).rounded() }

    /// Everything that has a size in the window takes the zoom: the bar, the column, the keys line,
    /// the views of SwiftUI, the window buttons and the font of the terminal.
    func applyZoom() {
        let zoom = self.zoom
        zoomFollowers = zoomFollowers.filter { $0(zoom) }
        Tips.windowZoom = zoom
        zoomedSizes?.bar.constant = barHeight
        keysRoom?.constant = (Theme.keysBar * zoom).rounded()
        followWidth()
        placeColumn(slide: false)
        placeWork(slide: false)
        let font = Self.terminalFont()
        for terminal in terminals.values where terminal.font != font {
            terminal.font = font
        }
        if let window { placeWindowButtons(window) }
    }

    /// The three buttons of the Mac stand in the middle of the bar, as the three of Windows do: the
    /// title of the system is only 28 points high, so its holder grows to the bar.
    ///
    /// AppKit lays the title out again when the window is shown, resized or leaves full screen, and
    /// puts the buttons back at the top; so the holder tells when its frame changes, and the buttons
    /// move back each time.
    ///
    /// In full screen macOS owns the title: it slides it in from the top and sets its frame again
    /// each time we set ours, which ended in a stack overflow (17.11). There the buttons stay where
    /// macOS puts them, and a frame set from inside this function never starts it again.
    func placeWindowButtons(_ window: NSWindow) {
        guard !placingButtons, !window.styleMask.contains(.fullScreen),
              let close = window.standardWindowButton(.closeButton),
              let holder = close.superview?.superview else { return }
        placingButtons = true
        defer { placingButtons = false }
        if holderWatch == nil {
            holder.postsFrameChangedNotifications = true
            holderWatch = NotificationCenter.default.addObserver(
                forName: NSView.frameDidChangeNotification, object: holder, queue: .main
            ) { [weak self, weak window] _ in
                MainActor.assumeIsolated {
                    if let self, let window { self.placeWindowButtons(window) }
                }
            }
        }

        let height = barHeight
        let frame = NSRect(x: holder.frame.minX, y: window.frame.height - height,
                           width: holder.frame.width, height: height)
        if holder.frame != frame {
            holder.frame = frame
        }
        for (index, kind) in [NSWindow.ButtonType.closeButton, .miniaturizeButton, .zoomButton].enumerated() {
            guard let button = window.standardWindowButton(kind) else { continue }
            button.setFrameOrigin(NSPoint(x: 16 + CGFloat(index) * 20,
                                          y: (height - button.frame.height) / 2))
        }
    }

    /// The window took the keyboard: the open session is seen, and its count goes.
    func windowDidBecomeKey(_ notification: Notification) {
        draw()
    }

    func windowDidResize(_ notification: Notification) {
        if let window { placeWindowButtons(window) }
        followWidth()
    }

    /// Below WindowPlace.narrowBelow, in points of the window before the zoom, the column folds by
    /// itself, and Cmd+B opens it for a while (D-595).
    func followWidth() {
        guard let width = window?.contentView?.bounds.width, width > 0 else { return }
        if state.windowWidth != width / zoom { state.windowWidth = width / zoom }
        let nowNarrow = WindowPlace.isNarrow(Double(width / zoom))
        if nowNarrow != narrow {
            narrow = nowNarrow
            narrowShown = false
        }
        placeColumn(slide: false)
        placeWork(slide: false)
    }

    func windowDidExitFullScreen(_ notification: Notification) {
        if let window { placeWindowButtons(window) }
    }

    func windowDidMiniaturize(_ notification: Notification) { state.glitches.inView = false }

    func windowDidDeminiaturize(_ notification: Notification) { state.glitches.inView = true }
}

extension TerminalHost {
    /// The order of the sessions of a folder in the list, top down.
    func rowOrderForCheck(_ folder: String) -> [String] {
        state.groups.first { $0.folder == folder }?.rows.map(\.id) ?? []
    }

    /// A row pressed in its middle, moved down by the given points in small steps as a hand
    /// would, and let go: real mouse events through the window, the way a person drags it.
    func dragRowForCheck(_ id: String, down: CGFloat, letGo: Bool = true, done: @escaping @MainActor () -> Void) {
        guard let window, let list = listView, let frame = state.rowFramesForCheck[id] else {
            done()
            return
        }
        let start = list.convert(NSPoint(x: frame.midX * zoom, y: (frame.midY + state.listTopForCheck) * zoom), to: nil)
        func send(_ type: NSEvent.EventType, _ dy: CGFloat) {
            // The window counts from the bottom, so down is a smaller y.
            let point = NSPoint(x: start.x, y: start.y - dy)
            if let event = NSEvent.mouseEvent(
                with: type, location: point, modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime,
                windowNumber: window.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1) {
                window.sendEvent(event)
            }
        }
        send(.leftMouseDown, 0)
        let steps = 12
        for step in 1...steps {
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.03 * Double(step)) {
                send(.leftMouseDragged, down * CGFloat(step) / CGFloat(steps))
            }
        }
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.03 * Double(steps + 3)) {
            if letGo { send(.leftMouseUp, down) }
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.8) { done() }
        }
    }
}
