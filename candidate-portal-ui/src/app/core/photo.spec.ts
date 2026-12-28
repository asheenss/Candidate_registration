import { cropToCard } from './photo';

describe('Photo', () => {
  it.each([
    ['already the right shape', 960, 1200, [0, 0, 960, 1200]],
    ['landscape: the middle', 1600, 1000, [400, 0, 800, 1000]],
    ['tall: nearer the top', 800, 1800, [0, 200, 800, 1000]],
    ['smaller than the card', 240, 300, [0, 0, 240, 300]],
  ])('crops a picture that is %s', (_, width, height, part) => {
    expect(cropToCard({ width, height })).toEqual(part);
  });
});
