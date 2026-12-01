export const cinemaTime = (value: string) => new Date(value).toLocaleTimeString([], { timeZone: 'Africa/Cairo', hour: '2-digit', minute: '2-digit' });
export const cinemaDateTime = (value: string) => new Date(value).toLocaleString([], { timeZone: 'Africa/Cairo' }) + ' Cairo';
