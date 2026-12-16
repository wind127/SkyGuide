(() => {
  'use strict';
  const byId = id => document.getElementById(id);
  const steps = window.skyGuideSteps;
  const tabs = [...document.querySelectorAll('[data-demo]')];
  const tips = {
    theme: '试着点蓝框里的齿轮，跟着箭头走。',
    export: '点「导出」，下一步可以故意选错一次。',
    format: '试试点 JPG，看看 SkyGuide 怎么纠正。',
    correct: '它看到了错误的格式。点 PNG 改回来。',
    confirm: '确认文件名和格式，点「导出为 PNG」。',
    network: '先检查网络，再按提示重试。'
  };
  const screen = byId('screen');
  const frame = byId('frame');
  const targets = byId('targets');
  const next = byId('next');
  const requested = new URLSearchParams(location.search).get('demo');
  let topic = tabs.some(tab => tab.dataset.demo === requested) ? requested : 'theme';
  let current = topic;
  let timer = 0;

  function notify(text) {
    clearTimeout(timer);
    const notice = byId('notice');
    notice.textContent = text;
    notice.classList.add('show');
    timer = setTimeout(() => notice.classList.remove('show'), 3000);
  }

  // The training surface, predictions and control bounds all come from the desktop app.
  // Only switch between static examples. No screen, audio or file permissions.
  function paint(key, focusTarget = false) {
    const data = steps[key];
    if (!data) return;
    current = key;
    tabs.forEach(tab => tab.setAttribute('aria-pressed', String(tab.dataset.demo === topic)));
    screen.dataset.frame = key;
    frame.src = 'assets/demo/' + key + '.png';
    frame.alt = data.title + '。' + data.detail;
    byId('goal').textContent = data.goal;
    const complete = data.buttons.length === 0;
    byId('instruction').textContent = complete ? '完成了！换个场景再试一次。' : tips[key] || data.title + '。' + data.detail;
    next.textContent = complete ? '再练一次 ↻' : '下一步 →';
    targets.replaceChildren();
    data.buttons.forEach(action => {
      const button = document.createElement('button');
      const [x, y, width, height] = action.rect;
      button.type = 'button';
      button.setAttribute('aria-label', action.label);
      button.title = action.label;
      Object.assign(button.style, {
        left: x * 100 + '%', top: y * 100 + '%',
        width: width * 100 + '%', height: height * 100 + '%'
      });
      button.addEventListener('click', event => paint(action.next, event.detail === 0));
      targets.append(button);
      const preload = new Image();
      preload.src = 'assets/demo/' + action.next + '.png';
    });
    if (focusTarget) (targets.firstElementChild || next).focus({ preventScroll: true });
  }

  if (steps) {
    tabs.forEach(tab => tab.addEventListener('click', () => {
      topic = tab.dataset.demo;
      paint(topic);
    }));
    next.addEventListener('click', () => paint(steps[current].buttons[0]?.next || topic));
    byId('reset').addEventListener('click', () => paint(topic));
    screen.addEventListener('click', event => {
      if (event.target !== frame) return;
      if (!steps[current].buttons.length) {
        paint(topic);
        return;
      }
      notify('请点箭头标出的控件，也可以点「下一步」。');
    });
    document.querySelectorAll('[data-try]').forEach(button => button.addEventListener('click', () => {
      topic = button.dataset.try;
      paint(topic === 'export' ? 'format' : topic);
      byId('demo').scrollIntoView({ block: 'center' });
      (targets.firstElementChild || next).focus({ preventScroll: true });
    }));
    paint(topic);
  }

  const prompt = byId('prompt');
  document.querySelectorAll('[data-copy]').forEach(button => button.addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText(prompt.textContent.trim());
      notify('已复制。粘贴给能操作本机的 AI 助手即可。');
    } catch {
      prompt.scrollIntoView({ block: 'center' });
      prompt.focus({ preventScroll: true });
      const range = document.createRange();
      range.selectNodeContents(prompt);
      const selection = window.getSelection();
      selection.removeAllRanges();
      selection.addRange(range);
      notify('已选中提示词，请复制后交给 AI 助手。');
    }
  }));
})();
