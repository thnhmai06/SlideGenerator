// Keeps Windows from opening a console window beside the release build.
#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

fn main() {
    slidefiller_desktop_lib::run()
}
