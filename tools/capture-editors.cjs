// Local-only screenshot fixture. The actual libraries create their toolbars and buttons.
// The scorer gets DOM bounds. SkyGuide only gets a screenshot and the request.
'use strict';
const assert = require('node:assert/strict');
const { createHash } = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');
const { chromium } = require('playwright-core');

const assets = path.resolve(__dirname, '../.local/editors');
const art = path.resolve(process.argv[2] || 'artifacts/site-demo/landscape.png');
const dist = path.join(assets, 'frames');
const sha = data => createHash('sha256').update(data).digest('hex');
const origin = 'https://fixture.invalid/';
const dimensions = {width: 1200, height: 720};
const text = '沿着湖边的小路走到山脚，等第一束光落在雪线上。';
const notes = '出发前把路线、集合时间和返程安排记在同一页。';
const tasks = {
  quill: [
    ['.ql-bold', '加粗'], ['.ql-italic', '斜体'], ['.ql-underline', '下划线'],
    ['.ql-strike', '中划线'], ['.ql-blockquote', '引用'], ['.ql-list[value=ordered]', '编号列表'],
    ['.ql-list[value=bullet]', '无序列表'], ['.ql-indent[value="-1"]', '减少缩进'],
    ['.ql-indent[value="+1"]', '增加缩进'], ['.ql-link', '插入链接'],
    ['.ql-image', '插入图片'], ['.ql-video', '插入视频']
  ],
  toast: [
    ['.heading', '标题样式'], ['.bold', '加粗'], ['.italic', '斜体'], ['.strike', '中划线'],
    ['.quote', '引用'], ['.bullet-list', '无序列表'], ['.ordered-list', '有序列表'], ['.task-list', '任务列表'],
    ['.table', '插入表格'], ['.image', '插入图片'], ['.link', '插入链接'], ['.code', '行内代码']
  ],
  photoswipe: [
    ['.pswp__button--arrow--prev', '上一张照片'], ['.pswp__button--arrow--next', '下一张照片'],
    ['.pswp__button--zoom', '放大'], ['.pswp__button--close', '关闭相册']
  ]
};

async function run() {
  fs.mkdirSync(dist, {recursive: true});
  const browser = await chromium.launch({channel: 'msedge', headless: true, args: ['--disable-gpu']});
  const rows = [];
  const failures = [];
  try {
    for (const [name, targets] of Object.entries(tasks)) {
      const page = await browser.newPage({viewport: dimensions, deviceScaleFactor: 1,
        reducedMotion: 'reduce', locale: 'zh-CN', serviceWorkers: 'block'});
      page.setDefaultTimeout(6000);
      page.on('pageerror', error => failures.push(error.message));
      await page.route('**/*', route => {
        const url = route.request().url();
        if (url === origin) return route.fulfill({contentType: 'text/html', body:
          '<!doctype html><meta charset="utf-8"><style>body{margin:0;background:#ebf1f8;color:#172e4b;font:17px "Microsoft YaHei UI",sans-serif}main{margin:48px auto;width:1016px;border-radius:5px;background:white;box-shadow:0 12px 48px #25497720}div.ql-editor{min-height:555px;padding:50px 84px;font-size:17px;line-height:1.9}h1{font-weight:600}</style><main><div id="editor"></div></main>'});
        if (url === origin + 'art.png') return route.fulfill({path: art, contentType: 'image/png'});
        failures.push('Unexpected request: ' + new URL(url).origin);
        return route.abort();
      });
      await page.goto(origin);
      const css = file => page.addStyleTag({path: path.join(assets, file)});
      const script = file => page.addScriptTag({path: path.join(assets, file)});
      if (name === 'quill') {
        await css('quill.snow.css');
        await script('quill.js');
        await page.evaluate(({text, notes}) => {
          const editor = new Quill('#editor', {theme: 'snow', modules: {toolbar: [
            ['bold', 'italic', 'underline', 'strike'], ['blockquote'],
            [{list: 'ordered'}, {list: 'bullet'}, {indent: '-1'}, {indent: '+1'}],
            ['link', 'image', 'video']
          ]}});
          editor.setText('晴空与湖　周末徒步计划\n\n' + text + '\n' + notes + '\n\n08:30　湖畔栈道集合\n10:00　观景台休息\n13:30　沿原路返回');
          editor.formatLine(0, 1, 'header', 1);
          editor.blur();
        }, {text, notes});
      } else if (name === 'toast') {
        await css('toastui-editor.css');
        await css('toastui-editor-dark.css');
        await script('toastui-editor-all.min.js');
        await page.evaluate(({text, notes}) => {
          document.body.style.background = '#1b2231';
          document.querySelector('main').style.background = '#23282d';
          new toastui.Editor({el: document.querySelector('#editor'), height: '625px', theme: 'dark',
            initialEditType: 'wysiwyg', autofocus: false, usageStatistics: false,
            initialValue: '# 山间日记\n\n' + text + '\n\n' + notes + '\n\n## 背包清单\n\n- 水壶\n- 防风外套\n- 纸质地图'});
        }, {text, notes});
      } else {
        await css('photoswipe.css');
        await script('photoswipe.umd.min.js');
        await page.evaluate(() => {
          const dataSource = [1,2,3].map(() => ({src: '/art.png', width: 1440, height: 900}));
          const viewer = new PhotoSwipe({dataSource, index: 1, showHideAnimationType: 'none',
            showAnimationDuration: 0, hideAnimationDuration: 0, zoomAnimationDuration: 0});
          viewer.init();
        });
        await page.waitForFunction(() => Array.from(document.images).some(i => i.naturalWidth === 1440));
      }
      await page.mouse.move(1170, 670);
      await page.evaluate(async () => { await document.fonts.ready; });
      await page.locator('button').first().waitFor();
      await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))));
      assert.deepEqual(failures, []);
      const filename = name + '.png';
      const view = await page.screenshot({path: path.join(dist, filename), animations: 'disabled', caret: 'hide'});
      for (const [selector, target] of targets) {
        const button = page.locator('button' + selector);
        assert.equal(await button.count(), 1, name + ' ' + selector);
        const rect = await button.boundingBox();
        assert(rect && rect.width > 0 && rect.height > 0 && rect.x >= 0 && rect.y >= 0);
        assert(rect.x + rect.width <= dimensions.width && rect.y + rect.height <= dimensions.height);
        assert(await button.isEnabled(), 'Disabled control ' + selector);
        const left = Math.floor(rect.x), top = Math.floor(rect.y);
        rows.push({app: name, img_filename: filename, data_source: 'windows', data_type: 'icon',
          instruction: '请帮我找' + target + '图标', sha256: sha(view),
          bbox: [left, top, Math.ceil(rect.x + rect.width) - left, Math.ceil(rect.y + rect.height) - top]});
      }
      console.log(name + ' · ' + targets.length + ' visible controls · ' + sha(view));
      await page.close();
    }
    assert.deepEqual(failures, []);
    assert.equal(rows.length, 28);
    fs.writeFileSync(path.join(dist, 'apps.json'), JSON.stringify(rows, null, 2) + '\n');
    console.log('Edge ' + browser.version() + ' · ' + rows.length + ' prompts');
  } finally { await browser.close(); }
}
run().catch(error => { console.error(error); process.exitCode = 1; });
