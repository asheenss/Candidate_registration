import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { catchError, firstValueFrom, of, throwError } from 'rxjs';
import { CandidateListItem, CandidateStatus } from '../core/candidate.models';
import { CandidateService } from '../core/candidate.service';
import { cropToCard, toBlob } from '../core/photo';
import { saveFile } from '../core/save-file';
import { cardFacts, initials } from './candidate-card';

/** Saves a candidate's ID card as a PNG image. */
@Injectable({ providedIn: 'root' })
export class IdCard {
  private readonly service = inject(CandidateService);
  private readonly snackBar = inject(MatSnackBar);

  async download(candidate: CandidateListItem): Promise<void> {
    try {
      const photo = candidate.hasPhoto ? await this.photo(candidate.id) : null;
      saveFile(await cardImage(candidate, photo), `${candidate.id}-id-card.png`);
      // The administrator already has the card, so a failure here is not worth a message.
      this.service.recordIdCardDownload(candidate.id).subscribe({ error: () => undefined });
    } catch {
      this.snackBar.open('The ID card could not be created. Please try again.', 'Close', {
        duration: 8000,
      });
    }
  }

  /** Null when the file no longer exists. The card is then made with initials. */
  private photo(id: string): Promise<Blob | null> {
    return firstValueFrom(
      this.service
        .photo(id)
        .pipe(
          catchError((error: unknown) =>
            error instanceof HttpErrorResponse && error.status === 404
              ? of(null)
              : throwError(() => error),
          ),
        ),
    );
  }
}

// The same design as candidate-card.scss. Change both together.
const SCALE = 3; // 960 pixels wide, sharp enough to print.
const WIDTH = 320;
const PADDING = 24;
const INNER_WIDTH = WIDTH - 2 * PADDING;
const RIGHT = WIDTH - PADDING;
const PICTURE_TOP = 46;
const PHOTO = { width: 96, height: 120 };
const INITIALS = { width: 64, height: 64 };
const STRIP_HEIGHT = 56;

const PETROL = '#0b4f55';
const PETROL_DEEP = '#07363b';
const SAFFRON = '#f2b33d';
const BADGES: Partial<Record<CandidateStatus, { background: string; color: string }>> = {
  Shortlisted: { background: SAFFRON, color: PETROL_DEEP },
  Selected: { background: '#2b7a45', color: '#fff' },
  Rejected: { background: '#b3261e', color: '#fff' },
};

const DISPLAY = "'Readex Pro', 'IBM Plex Sans Arabic', sans-serif";
const TEXT = "'IBM Plex Sans', 'IBM Plex Sans Arabic', sans-serif";
const FONTS = {
  initials: `500 25px ${DISPLAY}`,
  badge: `600 14px ${DISPLAY}`,
  newTag: `600 13px ${DISPLAY}`,
  name: `500 24px ${DISPLAY}`,
  job: `400 15px ${TEXT}`,
  fact: `400 14px ${TEXT}`,
  id: `600 22px ${DISPLAY}`,
};

async function cardImage(candidate: CandidateListItem, photo: Blob | null): Promise<Blob> {
  const picture = photo && (await createImageBitmap(photo));
  const name = `${candidate.firstName} ${candidate.lastName}`;

  const facts = cardFacts(candidate);

  // The browser only fetches the parts of a font that a page uses. If that fails, a standard font is used.
  const allText = [
    name,
    candidate.currentJobTitle,
    candidate.currentCompany,
    candidate.status,
    candidate.id,
    ...facts.flatMap(({ label, value }) => [label, value ?? '']),
  ].join(' ');
  await Promise.allSettled(Object.values(FONTS).map((font) => document.fonts.load(font, allText)));

  const canvas = document.createElement('canvas');
  const context = canvas.getContext('2d');
  if (!context) throw new Error('Drawing is not supported.');

  const wrap = (text: string, font: string, width = INNER_WIDTH) => {
    context.font = font;
    return wrapText(text, width, (part) => context.measureText(part).width);
  };
  const nameLines = wrap(name, FONTS.name);
  const jobLines = [candidate.currentJobTitle, candidate.currentCompany].flatMap((text) =>
    wrap(text, FONTS.job),
  );
  const factRows = facts.map(({ label, value }) => {
    context.font = FONTS.fact;
    const room = INNER_WIDTH - 16 - context.measureText(label).width;
    return { label, lines: wrap(value || '–', FONTS.fact, room) };
  });

  const { width: pictureWidth, height: pictureHeight } = picture ? PHOTO : INITIALS;
  const pictureBottom = PICTURE_TOP + pictureHeight;
  const nameTop = pictureBottom + 16;
  const jobTop = nameTop + nameLines.length * 32 + 6;
  const ruleTop = jobTop + jobLines.length * 22 + 18;
  const factsTop = ruleTop + 17;
  const factsHeight = factRows.reduce((sum, { lines }) => sum + lines.length * 20 + 6, -6);
  const stripTop = factsTop + factsHeight + 20;
  const height = stripTop + STRIP_HEIGHT;

  // Setting the size also resets the drawing state, so it comes before everything that is drawn.
  canvas.width = WIDTH * SCALE;
  canvas.height = height * SCALE;
  context.scale(SCALE, SCALE);
  context.textBaseline = 'middle';

  const box = (x: number, y: number, w: number, h: number, radius: number) => {
    context.beginPath();
    context.roundRect(x, y, w, h, radius);
  };
  const write = (
    text: string,
    x: number,
    middle: number,
    font: string,
    color: string,
    align: CanvasTextAlign = 'left',
  ) => {
    context.font = font;
    context.fillStyle = color;
    context.textAlign = align;
    context.fillText(text, x, middle);
  };

  box(0, 0, WIDTH, height, 18);
  context.clip();
  context.fillStyle = PETROL_DEEP;
  context.fillRect(0, 0, WIDTH, height);

  context.fillStyle = '#eef3f3';
  box(132, 18, 56, 10, 5);
  context.fill();

  if (candidate.status === 'New') {
    context.fillStyle = '#5f7073';
    box(WIDTH - 64, 16, 48, 24, 4);
    context.fill();
    write('New', WIDTH - 40, 29, FONTS.newTag, '#fff', 'center');
  }

  const badge = BADGES[candidate.status];
  box(PADDING, PICTURE_TOP, pictureWidth, pictureHeight, 8);
  if (picture) {
    context.save();
    context.clip();
    context.imageSmoothingQuality = 'high';
    context.drawImage(
      picture,
      ...cropToCard(picture),
      PADDING,
      PICTURE_TOP,
      pictureWidth,
      pictureHeight,
    );
    context.restore();
    picture.close();
  } else {
    context.fillStyle = PETROL;
    context.fill();
    const middle = PICTURE_TOP + (badge ? 26 : 33);
    write(initials(candidate), PADDING + 32, middle, FONTS.initials, '#fff', 'center');
  }

  if (badge) {
    const width = pictureWidth + (picture ? 16 : 32);
    const left = PADDING - 8;
    const bottom = pictureBottom - (picture ? 10 : -8);
    context.fillStyle = badge.background;
    box(left, bottom - 26, width, 26, 4);
    context.fill();
    write(candidate.status, left + width / 2, bottom - 12, FONTS.badge, badge.color, 'center');
  }

  context.direction = startsRightToLeft(name) ? 'rtl' : 'ltr';
  nameLines.forEach((line, i) => write(line, PADDING, nameTop + i * 32 + 17, FONTS.name, '#fff'));
  context.direction = 'ltr';
  jobLines.forEach((line, i) => write(line, PADDING, jobTop + i * 22 + 11, FONTS.job, '#cfe0e1'));

  context.fillStyle = 'rgb(255 255 255 / 18%)';
  context.fillRect(PADDING, ruleTop, INNER_WIDTH, 1);
  let top = factsTop;
  for (const { label, lines } of factRows) {
    write(label, PADDING, top + 10, FONTS.fact, '#a9c3c5');
    lines.forEach((line, i) => write(line, RIGHT, top + i * 20 + 10, FONTS.fact, '#fff', 'right'));
    top += lines.length * 20 + 6;
  }

  context.fillStyle = SAFFRON;
  context.fillRect(0, stripTop, WIDTH, STRIP_HEIGHT);
  write(candidate.id, PADDING, stripTop + STRIP_HEIGHT / 2 + 1, FONTS.id, PETROL_DEEP);

  return toBlob(canvas, 'image/png');
}

/** Breaks text into lines that fit, between words where possible. */
export function wrapText(text: string, width: number, measure: (text: string) => number): string[] {
  const lines: string[] = [];
  let line = '';
  for (const word of text.split(/\s+/).filter(Boolean)) {
    const longer = line ? `${line} ${word}` : word;
    if (measure(longer) <= width) {
      line = longer;
      continue;
    }
    if (line) lines.push(line);
    line = '';
    for (const character of word) {
      if (line && measure(line + character) > width) {
        lines.push(line);
        line = '';
      }
      line += character;
    }
  }
  return line ? [...lines, line] : lines;
}

/** Whether the first letter belongs to a right-to-left script, as dir="auto" decides it. */
const startsRightToLeft = (text: string) =>
  /^\P{L}*[\p{Script=Arabic}\p{Script=Hebrew}\p{Script=Syriac}\p{Script=Thaana}]/u.test(text);
