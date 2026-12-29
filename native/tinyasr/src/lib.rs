//! The C face of tinyasr that Aiko calls: open, push, finish, text, close.
//!
//! Every call catches a panic and turns it into an error. After one the session is over, and the
//! text heard before it can still be read. The model works on the thread of the caller alone, so
//! there is no other thread where a panic could go unseen.

use std::ffi::{CStr, c_char};
use std::panic::{AssertUnwindSafe, catch_unwind};
use std::{ptr, slice};

use tinyasr::{Event, Models, Options, Session, Word};

/// Grows when a function changes. Aiko checks it before the first use.
const VERSION: i32 = 1;

pub struct Speech {
    /// Empty after a panic: nothing calls into a session that broke half way.
    session: Option<Session<'static>>,
    models: *mut Models,
    done: String,
    reading: String,
}

impl Drop for Speech {
    fn drop(&mut self) {
        // The session borrows the models, so it goes first.
        self.session = None;
        // SAFETY: models came from Box::into_raw in open and is freed only here.
        drop(unsafe { Box::from_raw(self.models) });
    }
}

impl Speech {
    fn open(model: &str, silence: &str, language: &str, words: &[&str]) -> Option<Box<Speech>> {
        let mut models = Models::load_file(model, silence).ok()?;
        models.set_threads(1);
        let mut speech = Box::new(Speech {
            session: None,
            models: Box::into_raw(Box::new(models)),
            done: String::new(),
            reading: String::new(),
        });
        // SAFETY: the models live until Speech is dropped, and the session is dropped before them.
        let models: &'static Models = unsafe { &*speech.models };
        let mut session = Session::new(models, language, Options::default()).ok()?;
        if !words.is_empty() {
            session.set_context_phrases(words, 0.0);
        }
        speech.session = Some(session);
        Some(speech)
    }

    /// False when the model failed now or earlier.
    fn work(&mut self, step: impl FnOnce(&mut Session<'static>) -> Vec<Event>) -> bool {
        let Some(mut session) = self.session.take() else {
            return false;
        };
        let Some(events) = guarded(|| step(&mut session)) else {
            return false;
        };
        self.session = Some(session);
        for event in events {
            self.hear(event);
        }
        true
    }

    fn hear(&mut self, event: Event) {
        match event {
            Event::Commit(words) => {
                add(&mut self.done, &words);
                self.reading.clear();
            }
            Event::Replace(words) => {
                self.done.clear();
                add(&mut self.done, &words);
            }
            Event::Partial { open, tail } => {
                self.reading.clear();
                add(&mut self.reading, &open);
                add(&mut self.reading, &tail);
            }
            Event::Eou { .. } => {}
        }
    }
}

fn add(text: &mut String, words: &[Word]) {
    for word in words {
        if !text.is_empty() && !word.join {
            text.push(' ');
        }
        text.push_str(word.text.trim());
    }
}

/// None when the work panicked.
fn guarded<T>(work: impl FnOnce() -> T) -> Option<T> {
    catch_unwind(AssertUnwindSafe(work)).ok()
}

/// # Safety: text is null or a string that ends with a zero.
unsafe fn string<'a>(text: *const c_char) -> &'a str {
    if text.is_null() {
        return "";
    }
    unsafe { CStr::from_ptr(text) }.to_str().unwrap_or("")
}

#[unsafe(no_mangle)]
pub extern "C" fn aiko_speech_version() -> i32 {
    VERSION
}

/// Null when a file is missing or broken, or the model does not know the language. words is one
/// word or phrase a line: the recogniser leans towards them.
///
/// # Safety: every argument is null or a UTF-8 string that ends with a zero.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn aiko_speech_open(
    model: *const c_char,
    silence: *const c_char,
    language: *const c_char,
    words: *const c_char,
) -> *mut Speech {
    let (model, silence, language, words) = unsafe { (string(model), string(silence), string(language), string(words)) };
    let words: Vec<&str> = words.lines().map(str::trim).filter(|word| !word.is_empty()).collect();
    guarded(|| Speech::open(model, silence, language, &words)).flatten().map_or(ptr::null_mut(), Box::into_raw)
}

/// The next piece of the sound: 16 kHz, one channel. 0 when it was read, 1 when the model failed.
///
/// # Safety: speech came from aiko_speech_open and is not closed; samples has count values.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn aiko_speech_push(speech: *mut Speech, samples: *const f32, count: usize) -> i32 {
    let Some(speech) = (unsafe { speech.as_mut() }) else {
        return 1;
    };
    if samples.is_null() || count == 0 {
        return i32::from(speech.session.is_none());
    }
    let sound = unsafe { slice::from_raw_parts(samples, count) };
    i32::from(!speech.work(|session| session.push(sound)))
}

/// The end of the sound: every word is done after it. 0 or 1, as push.
///
/// # Safety: speech came from aiko_speech_open and is not closed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn aiko_speech_finish(speech: *mut Speech) -> i32 {
    let Some(speech) = (unsafe { speech.as_mut() }) else {
        return 1;
    };
    i32::from(!speech.work(Session::finish))
}

/// The words so far, UTF-8 without a zero at the end: reading 0 gives the words that will not
/// change, 1 those that still may. The pointer holds until the next call for the same speech.
///
/// # Safety: speech came from aiko_speech_open and is not closed; length points to a value.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn aiko_speech_text(speech: *const Speech, reading: i32, length: *mut usize) -> *const u8 {
    let Some(speech) = (unsafe { speech.as_ref() }) else {
        return ptr::null();
    };
    let text = if reading == 0 { &speech.done } else { &speech.reading };
    unsafe { *length = text.len() };
    text.as_ptr()
}

/// # Safety: speech is null or came from aiko_speech_open, and is not used after this.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn aiko_speech_close(speech: *mut Speech) {
    if !speech.is_null() {
        let speech = unsafe { Box::from_raw(speech) };
        guarded(|| drop(speech));
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn word(text: &str, join: bool) -> Word {
        Word { text: text.into(), start: 0.0, end: 0.0, join }
    }

    #[test]
    fn a_panic_comes_back_as_nothing() {
        assert_eq!(guarded(|| 7), Some(7));
        assert_eq!(guarded(|| -> i32 { panic!("the model broke") }), None);
    }

    #[test]
    fn words_that_join_have_no_space_before_them() {
        let mut text = String::new();
        add(&mut text, &[word("run", false), word(".net", true)]);
        add(&mut text, &[word("tests", false)]);
        assert_eq!(text, "run.net tests");
    }

    #[test]
    fn a_missing_or_broken_model_opens_nothing() {
        let broken = std::env::temp_dir().join(format!("aiko-tinyasr-{}.tzf", std::process::id()));
        std::fs::write(&broken, vec![0x5a_u8; 100_000]).unwrap();
        let path = broken.to_str().unwrap();
        assert!(guarded(|| Speech::open(path, path, "ru", &[])).flatten().is_none());
        assert!(guarded(|| Speech::open("nowhere", "nowhere", "ru", &[])).flatten().is_none());
        std::fs::remove_file(&broken).unwrap();
    }

    #[test]
    fn a_null_speech_is_a_failure_not_a_crash() {
        let mut length = 0;
        unsafe {
            assert_eq!(aiko_speech_push(ptr::null_mut(), ptr::null(), 0), 1);
            assert_eq!(aiko_speech_finish(ptr::null_mut()), 1);
            assert!(aiko_speech_text(ptr::null(), 0, &mut length).is_null());
            aiko_speech_close(ptr::null_mut());
        }
    }
}
