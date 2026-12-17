use super::*;
use media::{Action, Choices};

#[derive(Default)]
pub struct AudioMenu {
    pub visible: bool,
    choices: Option<Choices>,
    offset: usize,
}
impl AudioMenu {
    pub fn toggle(&mut self, feed: &media::Feed) {
        self.visible = !self.visible;
        self.offset = 0;
        self.choices = None;
        if self.visible {
            feed.send(Action::List);
        }
    }
    pub fn update(&mut self, feed: &media::Feed) -> bool {
        if let Some(menu) = feed.choices.try_iter().last() {
            self.offset = menu.selected.unwrap_or(0) / 2 * 2;
            self.choices = Some(menu);
            return true;
        }
        false
    }
    pub unsafe fn draw(&self, dc: HDC) {
        text(dc, 348, 42, 170, 15, 0xffffff, "Reproductores");
        icon(dc, 551, 53, 13, 0xe711);
        let Some(menu) = &self.choices else {
            text(dc, 348, 83, 192, 13, 0xc0baba, "Buscando sesiones…");
            return;
        };
        for row in 0..3 {
            let i = if row == 0 {
                None
            } else {
                Some(self.offset + row - 1)
            };
            let y = 72 + row as i32 * 29;
            let title = match i {
                None => "Automático",
                Some(0) if menu.labels.is_empty() => "Sin sesiones activas",
                Some(n) => match menu.labels.get(n) {
                    Some(t) => t,
                    None => continue,
                },
            };
            let checked = menu.selected == i;
            if checked {
                bar(dc, 343, y, 224, 27, 0x25291b);
                icon(dc, 551, y + 13, 12, 0xe73e);
            }
            text(
                dc,
                350,
                y + 4,
                187,
                13,
                if checked { PALE } else { 0xe8dfdf },
                title,
            );
        }
        if menu.labels.len() > 2 {
            label(
                dc,
                452,
                159,
                11,
                0xffcb71,
                &format!(
                    "Más sesiones   {}/{}   ›",
                    self.offset / 2 + 1,
                    menu.labels.len().div_ceil(2)
                ),
            );
        }
        bar(dc, 349, 180, 213, 1, 0x353131);
        label(dc, 398, 188, 13, 0xe7dddd, "Mezclador");
        label(dc, 514, 188, 13, 0xe7dddd, "Salida de audio");
    }
    pub fn click(&mut self, feed: &media::Feed, x: i32, y: i32) {
        if y < 70 {
            self.visible = false;
            return;
        }
        let Some(menu) = &self.choices else { return };
        match y {
            72..=158 => {
                let row = (y - 72) as usize / 29;
                let index = if row == 0 {
                    None
                } else {
                    Some(self.offset + row - 1)
                };
                if index.is_none_or(|n| n < menu.labels.len()) {
                    feed.send(Action::Choose(index));
                    self.visible = false;
                }
            }
            159..=179 if menu.labels.len() > 2 => {
                self.offset += 2;
                if self.offset >= menu.labels.len() {
                    self.offset = 0;
                }
            }
            181..=213 => {
                self.visible = false;
                let uri = if x < 452 {
                    "ms-settings:apps-volume"
                } else {
                    "ms-settings:sound"
                };
                let _ = std::process::Command::new("explorer.exe").arg(uri).spawn();
            }
            _ => {}
        }
    }
    #[cfg(test)]
    pub fn demo(&mut self) {
        self.visible = true;
        self.choices = Some(Choices {
            labels: vec!["Horizonte · Isla Lab".into(), "Radio · Navegador".into()],
            selected: Some(0),
        });
    }
}
