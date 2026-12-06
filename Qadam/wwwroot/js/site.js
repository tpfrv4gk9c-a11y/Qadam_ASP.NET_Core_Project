const themeToggle = document.getElementById('themeToggle');
if (themeToggle) {
  themeToggle.addEventListener('click', () => {
    document.body.classList.toggle('dark');
    localStorage.setItem('qadam-theme', document.body.classList.contains('dark') ? 'dark' : 'light');
  });
  if (localStorage.getItem('qadam-theme') === 'dark') document.body.classList.add('dark');
}
const menuToggle = document.getElementById('menuToggle');
if (menuToggle) {
  menuToggle.addEventListener('click', () => document.querySelector('.main-nav')?.classList.toggle('open'));
}
function checkAnswer(button, correct) {
  document.querySelectorAll('.answers button').forEach(b => b.disabled = true);
  button.classList.add(correct ? 'correct' : 'wrong');
  const feedback = document.getElementById('gameFeedback');
  if (correct) {
    feedback.textContent = 'Дұрыс! Жарайсың! +10 XP';
    document.getElementById('points').textContent = '10 XP';
  } else {
    feedback.textContent = 'Әлі дұрыс емес. Салыстыру үшін == операторын қолданамыз.';
  }
}
const chatForm = document.getElementById('chatForm');
if (chatForm) {
  chatForm.addEventListener('submit', e => {
    e.preventDefault();
    const input = document.getElementById('chatInput');
    const value = input.value.trim();
    if (!value) return;
    const messages = document.getElementById('chatMessages');
    const user = document.createElement('div');
    user.className = 'chat-bubble user';
    user.textContent = value;
    messages.appendChild(user);
    const answer = document.createElement('div');
    answer.className = 'chat-bubble assistant';
    const lower = value.toLowerCase();
    if (lower.includes('for') || lower.includes('цикл')) answer.textContent = 'for циклі — белгілі бір әрекетті бірнеше рет қайталау үшін қолданылады. Мысалы: for (int i = 0; i < 5; i++) { cout << i; }';
    else if (lower.includes('c++')) answer.textContent = 'C++ — жоғары өнімді бағдарламалау тілі. Оны үйренуді айнымалылардан, шарттардан және циклдерден бастаған дұрыс.';
    else if (lower.includes('python')) answer.textContent = 'Python — синтаксисі түсінікті бағдарламалау тілі. Алдымен print(), айнымалылар, if және for тақырыптарын меңгер.';
    else answer.textContent = 'Жақсы сұрақ! Бұл демо көмекші әзірге шектеулі жауап береді. Толық AI жауабы үшін кейін AI API байланыстырамыз.';
    messages.appendChild(answer);
    input.value = '';
    messages.scrollTop = messages.scrollHeight;
  });
}
