import AikoKit
import AppKit
import SwiftUI

/// The window of the terminal: the title bar of Aiko over the title of the system, with one row
/// of tabs (D-535), the column of sessions, and the stage of the terminal. The twin of TerminalPanel.cs and its
/// title bar (TerminalPanel.TitleBar.cs).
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
        let list = zoomed(SessionListView(state: state))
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
        for view in [bar, listHolder, list, stage, cover] as [NSView] {
            view.translatesAutoresizingMaskIntoConstraints = false
        }
        root.addSubview(listHolder)
        listHolder.addSubview(list)
        root.addSubview(stage)
        root.addSubview(cover)
        root.addSubview(bar)
        let pop = zoomed(ListPopView(state: state))
        pop.translatesAutoresizingMaskIntoConstraints = false
        pop.isHidden = true
        root.addSubview(pop)
        listPop = pop
        listPopWatch = state.$listPopOpen.sink { [weak pop] open in pop?.isHidden = !open }

        // The card of limits stands under the bar at the left edge of its tab, as large as it is.
        let limits = zoomed(LimitsPopView(state: state))
        limits.translatesAutoresizingMaskIntoConstraints = false
        root.addSubview(limits)
        limitsPop = limits
        let limitsLeading = limits.leadingAnchor.constraint(equalTo: root.leadingAnchor)
        self.limitsLeading = limitsLeading

        // The list keeps its width while its column slides, so it is cut, not squeezed.
        let listWidth = listHolder.widthAnchor.constraint(equalToConstant: 0)
        listWidthConstraint = listWidth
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
            listHolder.bottomAnchor.constraint(equalTo: root.bottomAnchor),
            listWidth,
            list.leadingAnchor.constraint(equalTo: listHolder.leadingAnchor),
            list.topAnchor.constraint(equalTo: listHolder.topAnchor),
            list.bottomAnchor.constraint(equalTo: listHolder.bottomAnchor),
            listInner,
            stage.leadingAnchor.constraint(equalTo: listHolder.trailingAnchor),
            stage.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            stage.topAnchor.constraint(equalTo: bar.bottomAnchor),
            stage.bottomAnchor.constraint(equalTo: root.bottomAnchor),
            cover.leadingAnchor.constraint(equalTo: stage.leadingAnchor),
            cover.trailingAnchor.constraint(equalTo: stage.trailingAnchor),
            cover.topAnchor.constraint(equalTo: stage.topAnchor),
            cover.bottomAnchor.constraint(equalTo: stage.bottomAnchor),
            pop.leadingAnchor.constraint(equalTo: root.leadingAnchor),
            pop.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            pop.topAnchor.constraint(equalTo: root.topAnchor),
            pop.bottomAnchor.constraint(equalTo: root.bottomAnchor),
            limits.topAnchor.constraint(equalTo: bar.bottomAnchor),
            limitsLeading,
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

    /// Everything that has a size in the window takes the zoom: the bar, the list, the card of
    /// limits, the views of SwiftUI, the window buttons and the font of the terminal.
    func applyZoom() {
        let zoom = self.zoom
        zoomFollowers = zoomFollowers.filter { $0(zoom) }
        Tips.windowZoom = zoom
        zoomedSizes?.bar.constant = barHeight
        zoomedSizes?.list.constant = Self.listWidth * zoom
        followWidth()
        placeList(animated: false)
        limitsLeading?.constant = state.limitsLeft * zoom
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

    /// Below WindowPlace.narrowBelow, in points of the window before the zoom, as on Windows: the
    /// list leaves its column for the pop-in under the tab of its environment (D-376, D-535). The
    /// tabs take the form TitleTabs gives this width.
    func followWidth() {
        guard let width = window?.contentView?.bounds.width, width > 0 else { return }
        let points = Double(width / zoom)
        let form = TitleTabs.form(for: points)
        if form != state.form {
            state.form = form
        }

        let narrow = WindowPlace.isNarrow(points)
        guard narrow != state.narrow else { return }
        state.narrow = narrow
        state.listPopOpen = false
        placeList(animated: false)
    }

    func windowDidExitFullScreen(_ notification: Notification) {
        if let window { placeWindowButtons(window) }
    }

    // ---- the tabs ----

    /// A click on an environment shows its sessions, as PickEnvironment on Windows. In a narrow
    /// window the list has no column: a click on the environment already shown opens it under its
    /// tab (D-535).
    func pickEnvironment(_ name: String) {
        closeLimits()
        if state.narrow && name == model.environment && office == nil && settings == nil {
            state.listPopLeft = state.tabFrames[name]?.minX ?? 0
            state.listPopOpen.toggle()
            return
        }

        toEnvironment(name)
    }

    /// The pointer came onto the tab of an environment or left it. The card opens after the wait
    /// of a tip, or at once when the card of another one is open; it closes a moment after the
    /// pointer left both the tab and the card, so the way between them is free.
    func hoverTab(_ name: String, _ inside: Bool) {
        limitsOpen?.cancel()
        guard inside else {
            closeLimitsSoon()
            return
        }

        limitsClose?.cancel()
        if state.limits != nil {
            openLimits(name)
            return
        }

        limitsOpen = Task { @MainActor [weak self] in
            try? await Task.sleep(for: .seconds(Motion.tipDelay))
            guard !Task.isCancelled else { return }
            self?.openLimits(name)
        }
    }

    func hoverLimits(_ inside: Bool) {
        limitsHovered = inside
        if inside {
            limitsClose?.cancel()
        } else {
            closeLimitsSoon()
        }
    }

    private func closeLimitsSoon() {
        limitsClose?.cancel()
        limitsClose = Task { @MainActor [weak self] in
            try? await Task.sleep(for: .milliseconds(200))
            guard !Task.isCancelled, let self, !self.limitsHovered else { return }
            self.closeLimits()
        }
    }

    /// The card of limits of an environment, from the same words the card of the menu bar draws.
    func openLimits(_ name: String) {
        guard let environment = Store.environments().environments.first(where: { $0.name == name }),
              let window else { return }
        let chosen = name == model.environment
        let block = cardOf().blocks.first { $0.name == name }
        let tone = state.tabs.first { $0.name == name }?.tone ?? .unknown
        let signal = chosen ? WindowSignals.of(state.groups.flatMap { $0.rows.map(\.state) }, limit: tone) : .quiet
        let left = state.tabFrames[name]?.minX ?? 0
        let room = window.frame.width / zoom - left - 24
        state.limitsLeft = left
        limitsLeading?.constant = left * zoom
        state.limits = LimitsPop(
            item: LimitCardItem(environment: name, block: block, direct: environment.directMode),
            width: LimitCardView.widthFor(room),
            signal: signal,
            percent: state.tabs.first { $0.name == name }?.percent)
    }

    func closeLimits() {
        limitsOpen?.cancel()
        limitsClose?.cancel()
        limitsHovered = false
        state.limits = nil
    }

    func placeList(animated: Bool) {
        let width = state.narrow ? 0 : Self.listWidth * zoom
        guard let constraint = listWidthConstraint, constraint.constant != width else { return }
        if animated && !Motion.reduceMotion {
            NSAnimationContext.runAnimationGroup { context in
                context.duration = 0.2
                context.allowsImplicitAnimation = true
                constraint.animator().constant = width
                window?.contentView?.layoutSubtreeIfNeeded()
            }
        } else {
            constraint.constant = width
        }
    }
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
        let start = list.convert(NSPoint(x: frame.midX * zoom, y: frame.midY * zoom), to: nil)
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
