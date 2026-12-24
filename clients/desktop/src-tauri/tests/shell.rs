use slidefiller_desktop_lib::shell::{notice_text, page_address};

#[test]
fn only_https_pages_are_opened() {
    let page = "https://github.com/thnhmai06/SlideGenerator#readme";
    assert_eq!(page_address(page).as_deref(), Some(page));

    for refused in [
        "http://github.com",
        "file:///etc/passwd",
        "javascript:alert(1)",
        "https:",
        "/usr/bin/true",
        "",
    ] {
        assert_eq!(page_address(refused), None, "{refused}");
    }
}

#[test]
fn the_signs_of_markup_in_a_name_are_shown_as_they_are() {
    let shown = if cfg!(target_os = "linux") {
        "R&amp;D &lt;b&gt;"
    } else {
        "R&D <b>"
    };
    assert_eq!(notice_text("R&D <b>"), shown);
}
