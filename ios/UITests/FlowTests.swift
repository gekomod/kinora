import XCTest

/// Przejście przez aplikację z udawanym serwerem (tizen/test/mock.js na porcie 8096).
final class FlowTests: XCTestCase {
    private let app = XCUIApplication()

    override func setUp() {
        continueAfterFailure = false
        app.launchArguments = ["-reset", "-AppleLanguages", "(pl)", "-AppleLocale", "pl_PL", "-hideAfter", "20",
                               "-mpvLog", "/tmp/kinora-mpv-\(Int(Date().timeIntervalSince1970)).log"]
        app.launch()
    }

    private func shot(_ name: String) {
        let a = XCTAttachment(screenshot: XCUIScreen.main.screenshot())
        a.name = name
        a.lifetime = .keepAlways
        add(a)
    }
    private func text(_ part: String) -> XCUIElement {
        app.descendants(matching: .any).matching(NSPredicate(format: "label CONTAINS %@", part)).firstMatch
    }
    private func element(_ id: String) -> XCUIElement { app.descendants(matching: .any).matching(identifier: id).firstMatch }
    @discardableResult private func see(_ e: XCUIElement, _ seconds: Double = 20, line: UInt = #line) -> XCUIElement {
        if !e.waitForExistence(timeout: seconds) { shot("brak"); print(app.debugDescription) }
        XCTAssertTrue(e.exists, "nie widać: \(e)", line: line)
        return e
    }
    private func connect() {
        see(app.textFields["server"]).tap()
        app.textFields["server"].typeText("127.0.0.1:8096\n")
        see(app.textFields["username"]).tap()
        app.textFields["username"].typeText("test\n")
    }
    private func signIn() {
        connect()
        app.secureTextFields["password"].typeText("test1234\n")
        see(element("home"))
        noPassword()
    }
    /// iOS pyta po zalogowaniu, czy zapisać hasło, i zasłania aplikację.
    /// Na świeżo uruchomionym symulatorze pytanie potrafi się spóźnić o kilkanaście sekund.
    private func noPassword() {
        let ask = NSPredicate(format: "label IN {'Not Now', 'Nie teraz'}")
        let owners = [app, XCUIApplication(bundleIdentifier: "com.apple.springboard")]
        let end = Date().addingTimeInterval(25)
        while Date() < end {
            for owner in owners {
                let button = owner.buttons.matching(ask).firstMatch
                if button.waitForExistence(timeout: 1) { button.tap(); sleep(1); return }
            }
        }
    }
    /// iPhone ma zakładki na dole, a iPad u góry i nie są tam „tab barem”.
    private func tab(_ name: String) {
        let bottom = app.tabBars.buttons[name]
        see(bottom.exists ? bottom : app.buttons[name].firstMatch).tap()
    }
    /// Pasek odtwarzacza sam się chowa, więc przed dotknięciem trzeba go przywołać.
    /// Może się też schować tuż po sprawdzeniu, stąd kolejne próby.
    private func panel() {
        for _ in 0..<3 where !element("playpause").waitForExistence(timeout: 1) {
            element("video").tap()
            if element("playpause").waitForExistence(timeout: 5) { return }
        }
        see(element("playpause"))
    }

    func testLogowanieHaslem() {
        see(app.textFields["server"])
        shot("01-adres")
        connect()
        shot("02-logowanie")
        app.secureTextFields["password"].typeText("zle\n")
        XCTAssertTrue(see(element("problem")).label.contains("Błędna nazwa"))
        app.secureTextFields["password"].tap()
        app.secureTextFields["password"].typeText("test1234\n")
        see(element("home"))
        noPassword()
        sleep(1)
        shot("03-start")
    }

    func testLogowanieKodemIProfil() {
        connect()
        app.buttons["quick"].tap()
        XCTAssertEqual(see(element("code")).label, "482913")
        shot("04-kod")
        see(element("home"))
        app.terminate()
        app.launchArguments.removeFirst()
        app.launch()
        see(app.staticTexts["Kto ogląda?"])
        shot("05-profile")
        app.buttons["test"].tap()
        see(element("home"))
    }

    func testBibliotekaISzukanie() {
        signIn()
        tab("Biblioteka")
        see(app.buttons["Wesoła Łąka"].firstMatch)
        shot("06-biblioteka")
        tab("Szukaj")
        let field = see(app.searchFields.firstMatch)
        field.tap()
        field.typeText("borsuk")
        see(app.buttons["Dzielny Borsuk i Zaginiona Latarnia"].firstMatch).tap()
        see(element("play"))
        sleep(1)
        shot("07-film")
        tab("Ustawienia")
        see(text("Preferowany dźwięk"))
        shot("08-ustawienia")
    }

    func testFilmSciezkiINapisy() {
        signIn()
        tab("Szukaj")
        let field = see(app.searchFields.firstMatch)
        field.tap()
        field.typeText("odkrywcy")
        see(app.buttons["Testowi Odkrywcy"].firstMatch).tap()
        let episode = see(element("episode-e0"))
        shot("09-serial")
        while !episode.isHittable { app.swipeUp() }
        episode.tap()

        see(element("video"))
        // Film naprawdę gra: pozycja rośnie.
        panel()
        let start = Date()
        while element("position").label < "0:02", Date().timeIntervalSince(start) < 40 { usleep(500_000); panel() }
        XCTAssertGreaterThanOrEqual(element("position").label, "0:02")
        shot("10-film-gra")
        element("playpause").tap()
        XCTAssertEqual(element("playpause").value as? String, "paused")

        element("audioMenu").tap()
        see(app.navigationBars["Dźwięk"])
        XCTAssertGreaterThanOrEqual(app.cells.count, 2, "film testowy ma dwie ścieżki dźwięku")
        shot("11-dzwiek")
        app.buttons["Gotowe"].tap()
        panel()
        element("subMenu").tap()
        see(element("subsSearch"))
        shot("12-napisy")
        element("subsSearch").tap()
        see(text("Testowi.Odkrywcy.S01E01.1080p.BluRay"))
        shot("13-szukanie-napisow")
        text("Testowi.Odkrywcy.S01E01.1080p.BluRay").tap()
        // Okno zamyka się dopiero, gdy napisy są dołączone.
        XCTAssertTrue(app.navigationBars["Szukaj napisów…"].waitForNonExistence(timeout: 30))
        panel()
        element("subMenu").tap()
        see(text("Polski pobrany"))
        shot("14-pobrane")
        app.buttons["Gotowe"].tap()
        panel()
        element("playpause").tap()
        sleep(2)
        shot("15-z-napisami")
        panel()
        element("playerBack").tap()
        see(element("episode-e0"))
        shot("16-powrot")
    }
}
