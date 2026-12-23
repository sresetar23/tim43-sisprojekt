window.API_BASE = window.API_BASE ?? (
  location.protocol === 'file:' || !['5027', '7015'].includes(location.port)
    ? 'http://localhost:5027'
    : ''
);
